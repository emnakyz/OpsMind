using Microsoft.EntityFrameworkCore;
using OpsMind.BuildingBlocks;
using OpsMind.Modules.Documents.Parsing;

namespace OpsMind.Modules.Documents;

internal sealed class DocumentSearch(DocumentsDbContext database, ITextEmbedder? embedder = null) : IDocumentSearch
{
    // Longer than an answer of a loaded model takes, shorter than a person waits.
    private static readonly TimeSpan _modelTimeout = TimeSpan.FromSeconds(10);

    // Far above what the largest tenant needs. Ends a search that waits or that the machine cannot cope with.
    private static readonly TimeSpan _databaseTimeout = TimeSpan.FromSeconds(5);

    public async Task<SearchResult?> SearchAsync(TenantId tenant, string query, CancellationToken cancellationToken)
    {
        // Like the text of the documents, so that both have the same form. PostgreSQL refuses NUL.
        query = PlainText.Clean(query).Trim();
        if (query.Length == 0)
        {
            return new SearchResult(MeaningSearched: false, []);
        }

        var vector = embedder is null ? null : (await embedder.EmbedAsync([query], _modelTimeout, cancellationToken))?[0];
        List<Row> rows;
        try
        {
            database.Database.SetCommandTimeout(_databaseTimeout);
            rows = await FindAsync(tenant.Value, query, vector is null ? null : EmbeddingWorker.ToSql(vector), embedder?.Model, cancellationToken);
        }
        catch (Exception exception) when (IsTimeout(exception))
        {
            return null;
        }

        return new SearchResult(vector is not null, [.. rows.Select(row => new SearchHit(
            row.DocumentId,
            row.Name,
            new SectionPlace(row.Page, row.Heading, row.FromLine, row.ToLine),
            row.Text,
            [.. row.ByWords ? [SearchMatch.Words] : Array.Empty<SearchMatch>(), .. row.ByMeaning ? [SearchMatch.Meaning] : Array.Empty<SearchMatch>()],
            row.UploadedAtUtc,
            row.UploadedBy,
            row.SectionNumber))]);
    }

    private static bool IsTimeout(Exception? exception) => exception is not null && (exception is TimeoutException || IsTimeout(exception.InnerException));

    // A heading can be as long as the document, so it is cut for the answer.
    //
    // "typed" holds the words as the parser of PostgreSQL cuts them, without the stop words of both languages. Each word then takes the forms that the column
    // "Words" can hold (see the migration). Joining them with "or" needs the way through text, which is safe because PostgreSQL quotes the words itself.
    //
    // Reciprocal rank fusion with the usual constant of 60. Equal scores: meaning measured better than words (ADR 0010).
    // shortcut: compares with every chunk of the tenant, add a vector index when that takes too long (ADR 0010).
    private Task<List<Row>> FindAsync(Guid tenant, string query, string? vector, string? model, CancellationToken cancellationToken) =>
        database.Database.SqlQuery<Row>(
            $"""
            WITH typed AS (
                SELECT word, translate(word, 'ı', 'i') AS folded
                FROM unnest(tsvector_to_array(to_tsvector('simple', translate({query}, 'Iİ/', 'ıi ')))) AS word),
            query AS MATERIALIZED (
                SELECT string_agg(form::text, ' | ')::tsquery AS words
                FROM typed, LATERAL (VALUES (plainto_tsquery('turkish', word)), (plainto_tsquery('english', folded)), (plainto_tsquery('simple', folded))) AS forms(form)
                WHERE numnode(plainto_tsquery('turkish', word)) > 0 AND numnode(plainto_tsquery('english', folded)) > 0),
            mine AS NOT MATERIALIZED (
                SELECT c.*, d."Name" FROM documents."Chunks" c JOIN documents."Documents" d ON d."Id" = c."DocumentId" WHERE d."TenantId" = {tenant}),
            by_words AS (
                SELECT m."Id", rank() OVER (ORDER BY ts_rank(m."Words", q.words) DESC) AS place FROM mine m JOIN query q ON m."Words" @@ q.words),
            by_meaning AS (
                SELECT near."Id", rank() OVER (ORDER BY near.similarity DESC) AS place
                FROM (SELECT m."Id", 1 - (m."Embedding" <=> {vector}::text::halfvec(1024)) AS similarity FROM mine m WHERE m."EmbeddingModel" = {model}::text) near
                WHERE near.similarity >= 0.45),
            fused AS (
                SELECT "Id", w.place AS words_place, n.place AS meaning_place, coalesce(1.0 / (60 + w.place), 0) + coalesce(1.0 / (60 + n.place), 0) AS score
                FROM by_words w FULL JOIN by_meaning n USING ("Id")),
            placed AS (
                SELECT f.*, c."DocumentId", c."SectionNumber", c."Text",
                    row_number() OVER (PARTITION BY c."DocumentId" ORDER BY f.score DESC, f.meaning_place, f."Id") AS place_in_document
                FROM fused f JOIN documents."Chunks" c ON c."Id" = f."Id")
            SELECT p."DocumentId", d."Name", s."Page", left(s."Heading", 200) AS "Heading", s."FromLine", s."ToLine", p."Text",
                p.words_place IS NOT NULL AS "ByWords", p.meaning_place IS NOT NULL AS "ByMeaning",
                d."UploadedAtUtc", d."UploadedBy", p."SectionNumber"
            FROM placed p JOIN documents."Documents" d ON d."Id" = p."DocumentId"
            JOIN documents."Sections" s ON s."DocumentId" = p."DocumentId" AND s."Number" = p."SectionNumber"
            WHERE p.place_in_document <= 3
            ORDER BY p.score DESC, p.meaning_place, p."Id"
            LIMIT 10
            """).ToListAsync(cancellationToken);

    private sealed record Row(Guid DocumentId, string Name, int? Page, string? Heading, int? FromLine, int? ToLine, string Text, bool ByWords, bool ByMeaning,
        DateTimeOffset UploadedAtUtc, Guid? UploadedBy, int SectionNumber);
}
