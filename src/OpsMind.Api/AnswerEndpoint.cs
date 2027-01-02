using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Http.HttpResults;
using OpsMind.BuildingBlocks;
using OpsMind.Modules.AiOrchestration;
using OpsMind.Modules.Documents;
using OpsMind.Modules.Identity;

namespace OpsMind.Api;

internal sealed record AnswerRequest(string? Question);

/// <param name="Sources">Exactly what the model was given, also when there is no answer. Empty when the search found nothing.</param>
/// <param name="MeaningSearched">False when only words were searched.</param>
internal sealed record AnswerResponse(
    [property: JsonConverter(typeof(JsonStringEnumConverter<ExplanationOutcome>))] ExplanationOutcome Outcome,
    IReadOnlyList<SourcedSentence> Sentences,
    IReadOnlyList<AnswerResponseSource> Sources,
    bool MeaningSearched);

/// <param name="Text">Untrusted text of the document.</param>
internal sealed record AnswerResponseSource(int Number, Guid DocumentId, string DocumentName, SectionPlace Place, string Text, DateTimeOffset UploadedAtUtc, string? UploadedBy);

/// <summary>Answers from the documents of a tenant (ADR 0011). Mapped only with accounts and a language model.</summary>
internal static class AnswerEndpoint
{
    public const string RateLimit = "answer";

    private const int MaxQuestionLength = 300;
    public const int MaxSources = 6;

    /// <param name="app">The host.</param>
    /// <param name="tenantOf">The tenant of the session. Never read the tenant from the request.</param>
    /// <param name="texts">The texts of the host.</param>
    /// <param name="searchSlots">Shared by everything that searches.</param>
    /// <param name="modelSlots">Shared by everything that asks the language model.</param>
    public static void MapAnswerEndpoint(
        this WebApplication app, Func<HttpContext, TenantId> tenantOf, IReadOnlyDictionary<Language, Texts> texts,
        PartitionedRateLimiter<TenantId> searchSlots, PartitionedRateLimiter<TenantId> modelSlots) =>
        app.MapPost("/api/v1/answers", async Task<Results<Ok<AnswerResponse>, ProblemHttpResult>> (
            AnswerRequest request, HttpContext context, IDocumentSearch search, IAccounts accounts, IAnswerer answerer, CancellationToken cancellationToken) =>
        {
            var language = context.GetLanguage();
            if (request.Question?.Trim() is not { Length: > 0 and <= MaxQuestionLength } question)
            {
                return Problem(ApiTexts.InvalidQuestion, StatusCodes.Status400BadRequest);
            }

            var tenant = tenantOf(context);
            var searched = await SearchEndpoint.SearchAsync(app, searchSlots, search, accounts, tenant, question, texts[language], cancellationToken);
            if (searched.Result is not Ok<SearchResult> { Value: { } found })
            {
                return (ProblemHttpResult)searched.Result;
            }

            var hits = found.Results.Take(MaxSources).ToList();
            using var slot = hits.Count == 0 ? null : modelSlots.AttemptAcquire(tenant);
            if (slot is { IsAcquired: false })
            {
                return Problem(ApiTexts.ModelBusy, StatusCodes.Status429TooManyRequests);
            }

            try
            {
                var answer = await answerer.AnswerAsync(question, [.. hits.Select(SourceOf)], language, cancellationToken);
                return TypedResults.Ok(new AnswerResponse(
                    answer.Outcome,
                    answer.Sentences,
                    Number(answer.Sources, hits),
                    found.MeaningSearched));
            }
            catch (ModelBusyException)
            {
                return Problem(ApiTexts.ModelBusy, StatusCodes.Status429TooManyRequests);
            }
            catch (ModelUnavailableException exception)
            {
                // The type only: messages can repeat what was sent.
                app.Logger.LogWarning("The language model is not available: {Cause}", exception.InnerException?.GetType().Name);
                return Problem(ApiTexts.AnswerModelUnavailable, StatusCodes.Status503ServiceUnavailable);
            }

            ProblemHttpResult Problem(string key, int statusCode) => TypedResults.Problem(texts[language][key], statusCode: statusCode);
        }).RequireRateLimiting(RateLimit);

    /// <summary>What the model is given of a hit.</summary>
    public static AnswerSource SourceOf(SearchHit hit) => new(hit.DocumentName, Describe(hit.Place), hit.Text);

    /// <param name="sent">What the model was given: the first of the hits, perhaps shortened.</param>
    public static IReadOnlyList<AnswerResponseSource> Number(IReadOnlyList<AnswerSource> sent, IReadOnlyList<SearchHit> hits) =>
        [.. sent.Zip(hits, (source, hit) => (source, hit)).Select((pair, index) => new AnswerResponseSource(
            index + 1, pair.hit.DocumentId, pair.hit.DocumentName, pair.hit.Place, pair.source.Text, pair.hit.UploadedAtUtc, pair.hit.UploadedBy))];

    private static string Describe(SectionPlace place) => place switch
    {
        { Page: { } page } => $"page {page}",
        { Heading.Length: > 0 } => $"below the heading \"{place.Heading}\"",
        { FromLine: { } from } => $"lines {from} to {place.ToLine}",
        _ => "beginning of the document",
    };
}
