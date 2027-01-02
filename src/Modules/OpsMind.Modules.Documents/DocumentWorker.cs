using Microsoft.EntityFrameworkCore;
using Npgsql;
using OpsMind.Modules.Documents.Parsing;

namespace OpsMind.Modules.Documents;

internal enum WorkResult
{
    NothingWaiting,

    /// <summary>Nothing to claim now, but documents are still in the hands of other workers, alive or dead.</summary>
    OthersAtWork,
    Processed,
    ParserHangs,
    ModelUnavailable,
}

internal sealed class DocumentWorker(DocumentsDbContext database)
{
    private const int MaxAttempts = 3;

    // A heading can be as long as the document, and every part of its section would carry it.
    private const int MaxHeadingLength = 200;

    // Longer than parsing may take plus reading and storing. After that the worker is taken for dead.
    private static readonly TimeSpan _claimLifetime = TimeSpan.FromMinutes(3);

    // Replaced by tests only, to stand in for files that hang or crash a parser.
    public Func<DocumentKind, byte[], CancellationToken, ParsedDocument> Parse { get; init; } = DocumentParser.Parse;

    public TimeSpan ParseLimit { get; init; } = TimeSpan.FromMinutes(2);

    /// <summary>Per tenant, because a search compares with all of them. With this many it takes about a second.</summary>
    public int MaxChunks { get; init; } = 50_000;

    public async Task<WorkResult> ProcessNextAsync(Guid worker, Action<Guid> claimed, CancellationToken cancellationToken)
    {
        await database.Database.ExecuteSqlAsync(
            $"""
            UPDATE documents."Documents" SET "Status" = 'Failed', "Failure" = 'Crashed'
            WHERE "Status" = 'Processing' AND "Attempts" >= {MaxAttempts} AND ("ClaimedBy" = {worker} OR "ClaimedAtUtc" < now() - {_claimLifetime})
            """,
            cancellationToken);

        if (await ClaimAsync(worker, cancellationToken) is not { } document)
        {
            return await database.Documents.AnyAsync(d => d.Status == DocumentStatus.Pending || d.Status == DocumentStatus.Processing, cancellationToken)
                ? WorkResult.OthersAtWork
                : WorkResult.NothingWaiting;
        }

        claimed(document.Id);
        try
        {
            return await ProcessAsync(document, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Stopping the worker says nothing about the file, so the attempt does not count.
            await Claimed(document).ExecuteUpdateAsync(
                set => set.SetProperty(d => d.Status, DocumentStatus.Pending).SetProperty(d => d.Attempts, d => d.Attempts - 1), CancellationToken.None);
            throw;
        }
    }

    // One statement and therefore committed before parsing starts: a file that kills the process has used up an attempt.
    // Tenants take turns, so that many documents of one do not hold up the others. Inside a tenant the oldest document comes first.
    private async Task<DocumentRecord?> ClaimAsync(Guid worker, CancellationToken cancellationToken) =>
        (await database.Documents.FromSql(
            $"""
            WITH next AS (
                SELECT d."Id", d."TenantId" FROM documents."Documents" d
                LEFT JOIN documents."Turns" t ON t."TenantId" = d."TenantId"
                WHERE d."Status" = 'Pending' OR (d."Status" = 'Processing' AND (d."ClaimedBy" = {worker} OR d."ClaimedAtUtc" < now() - {_claimLifetime}))
                ORDER BY t."LastTurnAtUtc" NULLS FIRST, d."UploadedAtUtc"
                LIMIT 1
                FOR UPDATE OF d SKIP LOCKED),
            turn AS (
                INSERT INTO documents."Turns" ("TenantId", "LastTurnAtUtc") SELECT "TenantId", clock_timestamp() FROM next
                ON CONFLICT ("TenantId") DO UPDATE SET "LastTurnAtUtc" = EXCLUDED."LastTurnAtUtc")
            UPDATE documents."Documents" d SET "Status" = 'Processing', "Attempts" = d."Attempts" + 1, "ClaimedAtUtc" = now(), "ClaimedBy" = {worker}
            FROM next WHERE d."Id" = next."Id"
            RETURNING d.*
            """).AsNoTracking().ToListAsync(cancellationToken)).SingleOrDefault();

    private async Task<WorkResult> ProcessAsync(DocumentRecord document, CancellationToken cancellationToken)
    {
        if (await database.Files.Where(file => file.DocumentId == document.Id).Select(file => file.Content).SingleOrDefaultAsync(cancellationToken) is not { } content)
        {
            return WorkResult.Processed; // Deleted in the meantime.
        }

        // Not disposed: a parser that hangs keeps using the token.
        var stop = new CancellationTokenSource();
        ParsedDocument parsed;
        try
        {
            var parsing = Task.Factory.StartNew(() => Parse(document.Kind, content, stop.Token), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
            parsed = await parsing.WaitAsync(ParseLimit, cancellationToken);
        }
        catch (TimeoutException)
        {
            await FailAsync(document, DocumentFailure.TimedOut, cancellationToken);
            return WorkResult.ParserHangs;
        }
        catch (ParsingException exception)
        {
            await FailAsync(document, exception.Failure, cancellationToken);
            return WorkResult.Processed;
        }
        finally
        {
            await stop.CancelAsync();
        }

        await StoreAsync(document, parsed, cancellationToken);
        return WorkResult.Processed;
    }

    private async Task StoreAsync(DocumentRecord document, ParsedDocument parsed, CancellationToken cancellationToken)
    {
        var chunks = parsed.Sections.SelectMany(section => ChunksOf(document, section.Number, section.Place.Heading, section.Text, parsed.Language)).ToList();
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        if (!await HasRoomAsync(document, chunks.Count, cancellationToken))
        {
            await transaction.RollbackAsync(cancellationToken);
            await FailAsync(document, DocumentFailure.QuotaExceeded, cancellationToken);
            return;
        }

        var stillClaimed = await Claimed(document).ExecuteUpdateAsync(
            set => set
                .SetProperty(d => d.Status, DocumentStatus.Ready)
                .SetProperty(d => d.Failure, (DocumentFailure?)null)
                .SetProperty(d => d.Language, parsed.Language)
                .SetProperty(d => d.SectionCount, parsed.Sections.Count),
            cancellationToken) > 0;
        if (!stillClaimed)
        {
            return;
        }

        await database.Sections.Where(section => section.DocumentId == document.Id).ExecuteDeleteAsync(cancellationToken);
        database.Sections.AddRange(parsed.Sections.Select(section => new SectionRecord
        {
            DocumentId = document.Id,
            Number = section.Number,
            Page = section.Place.Page,
            Heading = section.Place.Heading,
            FromLine = section.Place.FromLine,
            ToLine = section.Place.ToLine,
            Text = section.Text,
        }));
        database.Chunks.AddRange(chunks);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    /// <summary>Gives documents that were ready before there were chunks theirs, the oldest first. Does nothing for the others.</summary>
    /// <returns>How many documents stay without, because the database refuses their text or the tenant has no room.</returns>
    public async Task<int> AddMissingChunksAsync(CancellationToken cancellationToken)
    {
        var refused = 0;
        var documents = await database.Documents
            .Where(d => d.Status == DocumentStatus.Ready && !database.Chunks.Any(chunk => chunk.DocumentId == d.Id))
            .OrderBy(d => d.UploadedAtUtc).AsNoTracking().ToListAsync(cancellationToken);
        foreach (var document in documents)
        {
            try
            {
                refused += await AddMissingChunksAsync(document, cancellationToken) ? 0 : 1;
            }
            // One document must not keep the others from being found. Without a connection all would fail, so that is not caught.
            catch (Exception exception) when (exception.GetBaseException() is PostgresException)
            {
                refused++;
            }

            database.ChangeTracker.Clear();
        }

        return refused;
    }

    private async Task<bool> AddMissingChunksAsync(DocumentRecord document, CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var sections = await database.Sections.AsNoTracking().Where(section => section.DocumentId == document.Id).OrderBy(section => section.Number).ToListAsync(cancellationToken);
        var chunks = sections.SelectMany(section => ChunksOf(document, section.Number, section.Heading, section.Text, document.Language)).ToList();
        if (chunks.Count > 0 && !await HasRoomAsync(document, chunks.Count, cancellationToken))
        {
            return false;
        }

        // A worker may have replaced the text or added the chunks since the list was made. From here on it waits.
        var unchanged = (await database.Documents.FromSql($"""SELECT * FROM documents."Documents" WHERE "Id" = {document.Id} FOR UPDATE""").AsNoTracking().ToListAsync(cancellationToken))
            .Any(now => now.Status == DocumentStatus.Ready && now.Attempts == document.Attempts);
        if (unchanged && !await database.Chunks.AnyAsync(chunk => chunk.DocumentId == document.Id, cancellationToken))
        {
            database.Chunks.AddRange(chunks);
            await database.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        return true;
    }

    // Holds the lock of the tenant until the end of the transaction, so that parallel workers cannot exceed the limit together.
    private async Task<bool> HasRoomAsync(DocumentRecord document, int chunks, CancellationToken cancellationToken)
    {
        await database.LockTenantAsync(document.TenantId, cancellationToken);
        return chunks + await database.Chunks.CountAsync(
            chunk => chunk.DocumentId != document.Id && chunk.Section!.Document!.TenantId == document.TenantId, cancellationToken) <= MaxChunks;
    }

    private static IEnumerable<ChunkRecord> ChunksOf(DocumentRecord document, int section, string? heading, string text, string? language) =>
        Chunker.Split(text, heading).Select((part, index) => new ChunkRecord
        {
            DocumentId = document.Id,
            SectionNumber = section,
            Number = index + 1,
            Context = index == 0 || string.IsNullOrEmpty(heading) ? document.Name : $"{document.Name}\n{Chunker.Shorten(heading, MaxHeadingLength)}", // The first part starts with the heading.
            Text = part,
            Language = language,
        });

    private async Task FailAsync(DocumentRecord document, DocumentFailure failure, CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var stillClaimed = await Claimed(document).ExecuteUpdateAsync(
            set => set
                .SetProperty(d => d.Status, DocumentStatus.Failed)
                .SetProperty(d => d.Failure, failure)
                .SetProperty(d => d.Language, (string?)null)
                .SetProperty(d => d.SectionCount, 0),
            cancellationToken) > 0;
        if (stillClaimed)
        {
            await database.Sections.Where(section => section.DocumentId == document.Id).ExecuteDeleteAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }

    // No row when the document was deleted, or when this worker was taken for dead and another one has it.
    private IQueryable<DocumentRecord> Claimed(DocumentRecord document) =>
        database.Documents.Where(d => d.Id == document.Id && d.Status == DocumentStatus.Processing && d.Attempts == document.Attempts);
}
