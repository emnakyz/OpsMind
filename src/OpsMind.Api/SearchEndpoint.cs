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

    // Each running search compares with all chunks of its tenant.
    private const int MaxRunningPerTenant = 2;
    private const int MaxRunning = 6;

    /// <param name="tenantOf">The tenant of the session. Never read the tenant from the request.</param>
    public static void MapSearchEndpoint(this WebApplication app, Func<HttpContext, TenantId> tenantOf, IReadOnlyDictionary<Language, Texts> texts)
    {
        var slots = TenantSlots.Create(MaxRunningPerTenant, MaxRunning);

        // POST although it changes nothing: addresses end up in logs and in the history of browsers.
        app.MapPost("/api/v1/search", async Task<Results<Ok<SearchResult>, ProblemHttpResult>> (
            SearchRequest request, HttpContext context, IDocumentSearch search, CancellationToken cancellationToken) =>
        {
            if (request.Query?.Trim() is not { Length: > 0 and <= MaxQueryLength } query)
            {
                return Problem(ApiTexts.SearchInvalidQuery, StatusCodes.Status400BadRequest);
            }

            var tenant = tenantOf(context);
            using var slot = slots.AttemptAcquire(tenant);
            if (!slot.IsAcquired)
            {
                return Problem(ApiTexts.SearchBusy, StatusCodes.Status429TooManyRequests);
            }

            if (await search.SearchAsync(tenant, query, cancellationToken) is not { } result)
            {
                app.Logger.LogWarning("A search took too long and was ended");
                return Problem(ApiTexts.SearchTooSlow, StatusCodes.Status503ServiceUnavailable);
            }

            return TypedResults.Ok(result);

            ProblemHttpResult Problem(string key, int statusCode) => TypedResults.Problem(texts[context.GetLanguage()][key], statusCode: statusCode);
        }).RequireRateLimiting(RateLimit);
    }
}
