using System.Globalization;
using Microsoft.EntityFrameworkCore;

namespace OpsMind.Modules.Documents;

/// <summary>Gives chunks the vectors that search by meaning needs. Documents can be read and found by words without it.</summary>
internal sealed class EmbeddingWorker(DocumentsDbContext database, ITextEmbedder? embedder = null)
{
    // A model on a small computer needs seconds for this many.
    public const int BatchSize = 16;

    // Any number that nothing else in the database uses.
    private const long LockKey = 7_020_010;

    // Loading a model from a slow disk takes minutes.
    private static readonly TimeSpan _timeout = TimeSpan.FromMinutes(6);

    /// <summary>Embeds up to <paramref name="size"/> chunks of one tenant that have no vector of the configured model.</summary>
    public async Task<WorkResult> EmbedNextAsync(int size, CancellationToken cancellationToken)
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
            var chunks = await TakeTurnAsync(embedder.Model, size, cancellationToken);
            if (chunks.Count == 0)
            {
                return WorkResult.NothingWaiting;
            }

            var ids = chunks.Select(chunk => chunk.Id).ToArray();
            if (await embedder.EmbedAsync([.. chunks.Select(chunk => $"{chunk.Context}\n{chunk.Text}")], _timeout, cancellationToken) is not { } vectors)
            {
                // To the back of the queue, because a text that the model cannot take must not hold up the others.
                await database.Chunks.Where(chunk => ids.Contains(chunk.Id)).ExecuteUpdateAsync(
                    set => set.SetProperty(chunk => chunk.EmbeddingFailedAtUtc, _ => DateTimeOffset.UtcNow), cancellationToken);
                return WorkResult.ModelUnavailable;
            }

            // A chunk that was deleted or replaced in the meantime has lost its ID.
            await database.Database.ExecuteSqlAsync(
                $"""
                UPDATE documents."Chunks" c SET "Embedding" = v.embedding::halfvec(1024), "EmbeddingModel" = {embedder.Model}, "EmbeddingFailedAtUtc" = NULL
                FROM unnest({ids}, {vectors.Select(ToSql).ToArray()}) AS v(id, embedding) WHERE c."Id" = v.id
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

    // Tenants take turns like in DocumentWorker. "<" and ">" instead of "<>", which cannot use the index when nearly all chunks are done.
    private Task<List<WaitingChunk>> TakeTurnAsync(string model, int size, CancellationToken cancellationToken) =>
        database.Database.SqlQuery<WaitingChunk>(
            $"""
            WITH waiting AS NOT MATERIALIZED (
                SELECT d."TenantId", d."UploadedAtUtc", c."Id", c."Context", c."Text", c."EmbeddingFailedAtUtc"
                FROM documents."Chunks" c JOIN documents."Documents" d ON d."Id" = c."DocumentId"
                WHERE c."EmbeddingModel" IS NULL OR c."EmbeddingModel" < {model} OR c."EmbeddingModel" > {model}),
            next AS (
                SELECT w."TenantId" FROM waiting w LEFT JOIN documents."Turns" t ON t."TenantId" = w."TenantId"
                ORDER BY t."LastEmbeddingAtUtc" NULLS FIRST, w."UploadedAtUtc"
                LIMIT 1),
            turn AS (
                INSERT INTO documents."Turns" ("TenantId", "LastTurnAtUtc", "LastEmbeddingAtUtc") SELECT "TenantId", '-infinity', clock_timestamp() FROM next
                ON CONFLICT ("TenantId") DO UPDATE SET "LastEmbeddingAtUtc" = EXCLUDED."LastEmbeddingAtUtc")
            SELECT w."Id", w."Context", w."Text"
            FROM waiting w JOIN next ON next."TenantId" = w."TenantId"
            ORDER BY w."EmbeddingFailedAtUtc" NULLS FIRST, w."Id"
            LIMIT {size}
            """).ToListAsync(cancellationToken);

    private sealed record WaitingChunk(long Id, string Context, string Text);
}
