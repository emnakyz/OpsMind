using Microsoft.AspNetCore.Http.HttpResults;
using OpsMind.BuildingBlocks;
using OpsMind.Modules.Documents;

namespace OpsMind.Api;

/// <param name="Query">A question or words, in any language.</param>
internal sealed record SearchRequest(string? Query);

/// <summary>Search in the documents of a tenant (ADR 0010). Mapped only with accounts.</summary>
internal static class SearchEndpoint
{
    public const string RateLimit = "search";

    private const int MaxQueryLength = 300;

    /// <param name="tenantOf">The tenant of the session. Never read the tenant from the request.</param>
    public static void MapSearchEndpoint(this WebApplication app, Func<HttpContext, TenantId> tenantOf, IReadOnlyDictionary<Language, Texts> texts) =>
        // POST although it changes nothing: addresses end up in logs and in the history of browsers.
        app.MapPost("/api/v1/search", async Task<Results<Ok<SearchResult>, ProblemHttpResult>> (
            SearchRequest request, HttpContext context, IDocumentSearch search, CancellationToken cancellationToken) =>
            request.Query?.Trim() is { Length: > 0 and <= MaxQueryLength } query
                ? TypedResults.Ok(await search.SearchAsync(tenantOf(context), query, cancellationToken))
                : TypedResults.Problem(texts[context.GetLanguage()][ApiTexts.InvalidSearch], statusCode: StatusCodes.Status400BadRequest)).RequireRateLimiting(RateLimit);
}
