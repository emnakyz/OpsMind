using System.Globalization;
using Microsoft.EntityFrameworkCore;

namespace OpsMind.Modules.Documents;

/// <summary>Gives chunks the vectors that search by meaning needs. Documents can be read and found by words without it.</summary>
internal sealed class EmbeddingWorker(DocumentsDbContext database, ITextEmbedder? embedder = null)
{
    // A model on a small computer needs seconds for this many.
    private const int BatchSize = 16;

    // Once with others and twice alone.
    private const int MaxFailures = 3;

    // Any number that nothing else in the database uses.
    private const long LockKey = 7_020_010;

    // Loading a model from a slow disk takes minutes.
    private static readonly TimeSpan _timeout = TimeSpan.FromMinutes(6);

    /// <summary>Embeds the next chunks of one tenant that have no vector of the configured model.</summary>
    public async Task<WorkResult> EmbedNextAsync(CancellationToken cancellationToken)
    {
        if (embedder is null)
        {
            return WorkResult.NothingWaiting;
        }

        // One batch at a time for all workers: a local model answers one request after the other anyway. The lock belongs to the connection, so it ends
        // with a worker that dies, and unlike a transaction it blocks nobody who deletes or replaces a document during a slow answer.
        await database.Database.OpenConnectionAsync(cancellationToken);
        if (!(await database.Database.SqlQuery<bool>($"SELECT pg_try_advisory_lock({LockKey}) AS \"Value\"").ToListAsync(cancellationToken))[0])
        {
            return WorkResult.OthersAtWork;
        }

        try
        {
            var chunks = await FindNextAsync(embedder.Model, cancellationToken);
            if (chunks.Count == 0)
            {
                return WorkResult.NothingWaiting;
            }

            var ids = chunks.Select(chunk => chunk.Id).ToArray();
            if (await embedder.EmbedAsync([.. chunks.Select(chunk => $"{chunk.Context}\n{chunk.Text}")], _timeout, cancellationToken) is { } vectors)
            {
                // A chunk that was deleted or replaced in the meantime has lost its ID.
                await database.Database.ExecuteSqlAsync(
                    $"""
                    UPDATE documents."Chunks" c SET "Embedding" = v.embedding::halfvec(1024), "EmbeddingModel" = {embedder.Model}, "EmbeddingFailures" = 0
                    FROM unnest({ids}, {vectors.Select(ToSql).ToArray()}) AS v(id, embedding) WHERE c."Id" = v.id
                    """,
                    cancellationToken);
            }
            // Servers answer a text they cannot take like any other trouble. If a harmless one fails too, it is the model, and nobody loses a turn.
            else if (await embedder.EmbedAsync(["OpsMind"], _timeout, cancellationToken) is null)
            {
                return WorkResult.ModelUnavailable;
            }
            else
            {
                await database.Database.ExecuteSqlAsync(
                    $"""
                    UPDATE documents."Chunks" SET "EmbeddingFailures" = "EmbeddingFailures" + 1 WHERE "Id" = ANY({ids});
                    UPDATE documents."Chunks" SET "Embedding" = NULL, "EmbeddingModel" = {embedder.Model}, "EmbeddingFailures" = 0
                    WHERE "Id" = ANY({ids}) AND "EmbeddingFailures" >= {MaxFailures}
                    """,
                    cancellationToken);
            }

            await database.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO documents."Turns" ("TenantId", "LastTurnAtUtc", "LastEmbeddingAtUtc") VALUES ({chunks[0].TenantId}, '-infinity', clock_timestamp())
                ON CONFLICT ("TenantId") DO UPDATE SET "LastEmbeddingAtUtc" = EXCLUDED."LastEmbeddingAtUtc"
                """,
                cancellationToken);
            return WorkResult.Processed;
        }
        finally
        {
            await database.Database.ExecuteSqlAsync($"SELECT pg_advisory_unlock({LockKey})", CancellationToken.None);
        }
    }

    public static string ToSql(float[] vector) => $"[{string.Join(',', vector.Select(number => number.ToString(CultureInfo.InvariantCulture)))}]";

    // Tenants take turns like in DocumentWorker, but those with new chunks come before those with refused ones only, which are tried one by one.
    // Mostly nothing waits. The index on the model finds that out at once, but only with "<" and ">" instead of "<>".
    private Task<List<WaitingChunk>> FindNextAsync(string model, CancellationToken cancellationToken) =>
        database.Database.SqlQuery<WaitingChunk>(
            $"""
            WITH next AS MATERIALIZED (
                SELECT d."TenantId", first."EmbeddingFailures" > 0 AS refused
                FROM documents."Documents" d
                CROSS JOIN LATERAL (
                    SELECT c."EmbeddingFailures" FROM documents."Chunks" c
                    WHERE c."DocumentId" = d."Id" AND c."EmbeddingModel" IS DISTINCT FROM {model}
                    ORDER BY c."EmbeddingFailures" LIMIT 1) first
                LEFT JOIN documents."Turns" t ON t."TenantId" = d."TenantId"
                WHERE EXISTS (SELECT FROM documents."Chunks" w WHERE w."EmbeddingModel" IS NULL OR w."EmbeddingModel" < {model} OR w."EmbeddingModel" > {model})
                ORDER BY refused, t."LastEmbeddingAtUtc" NULLS FIRST, d."UploadedAtUtc"
                LIMIT 1)
            SELECT c."Id", next."TenantId", c."Context", c."Text"
            FROM next JOIN documents."Documents" d ON d."TenantId" = next."TenantId" JOIN documents."Chunks" c ON c."DocumentId" = d."Id"
            WHERE (c."EmbeddingModel" IS NULL OR c."EmbeddingModel" < {model} OR c."EmbeddingModel" > {model}) AND (c."EmbeddingFailures" > 0) = next.refused
            ORDER BY c."EmbeddingFailures", c."Id"
            LIMIT (SELECT CASE WHEN refused THEN 1 ELSE {BatchSize} END FROM next)
            """).ToListAsync(cancellationToken);

    private sealed record WaitingChunk(long Id, Guid TenantId, string Context, string Text);
}
