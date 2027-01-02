using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Http.HttpResults;
using OpsMind.BuildingBlocks;
using OpsMind.Modules.Documents;
using OpsMind.Modules.Identity;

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

    /// <summary>For everything that searches.</summary>
    public static PartitionedRateLimiter<TenantId> CreateSlots() => TenantSlots.Create(MaxRunningPerTenant, MaxRunning);

    /// <param name="app">The host.</param>
    /// <param name="tenantOf">The tenant of the session. Never read the tenant from the request.</param>
    /// <param name="texts">The texts of the host.</param>
    /// <param name="slots">Shared by everything that searches.</param>
    public static void MapSearchEndpoint(
        this WebApplication app, Func<HttpContext, TenantId> tenantOf, IReadOnlyDictionary<Language, Texts> texts, PartitionedRateLimiter<TenantId> slots) =>
        // POST although it changes nothing: addresses end up in logs and in the history of browsers.
        app.MapPost("/api/v1/search", async Task<Results<Ok<SearchResult>, ProblemHttpResult>> (
            SearchRequest request, HttpContext context, IDocumentSearch search, IAccounts accounts, CancellationToken cancellationToken) =>
        {
            var hostTexts = texts[context.GetLanguage()];
            return request.Query?.Trim() is { Length: > 0 and <= MaxQueryLength } query
                ? await SearchAsync(app, slots, search, accounts, tenantOf(context), query, hostTexts, cancellationToken)
                : TypedResults.Problem(hostTexts[ApiTexts.SearchInvalidQuery], statusCode: StatusCodes.Status400BadRequest);
        }).RequireRateLimiting(RateLimit);

    /// <summary>Searches when there is a slot, which is free again when this method returns.</summary>
    public static async Task<Results<Ok<SearchResult>, ProblemHttpResult>> SearchAsync(
        WebApplication app, PartitionedRateLimiter<TenantId> slots, IDocumentSearch search, IAccounts accounts, TenantId tenant, string query, Texts texts,
        CancellationToken cancellationToken)
    {
        using var slot = slots.AttemptAcquire(tenant);
        if (!slot.IsAcquired)
        {
            return TypedResults.Problem(texts[ApiTexts.SearchBusy], statusCode: StatusCodes.Status429TooManyRequests);
        }

        if (await search.SearchAsync(tenant, query, cancellationToken) is not { } result)
        {
            app.Logger.LogWarning("A search took too long and was ended");
            return TypedResults.Problem(texts[ApiTexts.SearchTooSlow], statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        var names = await accounts.GetDisplayNamesAsync(tenant, cancellationToken);
        return TypedResults.Ok(result with
        {
            Results = [.. result.Results.Select(hit => hit with { UploadedBy = hit.UploaderId is { } id ? names.GetValueOrDefault(id) : null })],
        });
    }
}
