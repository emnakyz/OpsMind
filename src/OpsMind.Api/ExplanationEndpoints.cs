using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Http.HttpResults;
using OpsMind.BuildingBlocks;
using OpsMind.Modules.AiOrchestration;
using OpsMind.Modules.Incidents;

namespace OpsMind.Api;

/// <param name="At">ISO 8601 timestamp with an offset.</param>
/// <param name="Question">Null asks for a summary.</param>
internal sealed record ExplanationRequest(string? At, string? Question);

internal sealed record ExplanationResponse(
    [property: JsonConverter(typeof(JsonStringEnumConverter<ExplanationOutcome>))] ExplanationOutcome Outcome,
    IReadOnlyList<ExplainedSentence> Sentences);

internal static class ExplanationEndpoints
{
    public const string RateLimit = "explanation";

    private const int MaxQuestionLength = 300;

    /// <param name="app">The host.</param>
    /// <param name="getTenant">The tenant of the session or of the demo.</param>
    /// <param name="texts">The texts of the host.</param>
    /// <param name="modelSlots">Shared by everything that asks the language model.</param>
    public static void MapExplanationEndpoint(
        this WebApplication app, Func<HttpContext, TenantId> getTenant, IReadOnlyDictionary<Language, Texts> texts, PartitionedRateLimiter<TenantId> modelSlots)
    {
        app.MapPost("/api/v1/incidents/{id}/explanation", async Task<Results<Ok<ExplanationResponse>, NotFound, ProblemHttpResult>> (
            string id, ExplanationRequest request, HttpContext context, IIncidentQueries incidents, IExplainer explainer, CancellationToken cancellationToken) =>
        {
            var language = context.GetLanguage();
            var question = request.Question?.Trim();

            if (!IncidentEndpoints.TryParseMoment(request.At, out var moment))
            {
                return Problem(ApiTexts.InvalidMoment, StatusCodes.Status400BadRequest);
            }

            if (question?.Length is 0 or > MaxQuestionLength)
            {
                return Problem(ApiTexts.InvalidQuestion, StatusCodes.Status400BadRequest);
            }

            var tenant = getTenant(context);
            if (incidents.GetReplay(tenant, id, language) is not { } replay || incidents.GetAnalysis(tenant, id, moment, language) is not { } analysis)
            {
                return TypedResults.NotFound();
            }

            using var slot = modelSlots.AttemptAcquire(tenant);
            if (!slot.IsAcquired)
            {
                return Problem(ApiTexts.ModelBusy, StatusCodes.Status429TooManyRequests);
            }

            try
            {
                var explanation = await explainer.ExplainAsync(BriefOf(replay, analysis), question, language, cancellationToken);
                return TypedResults.Ok(new ExplanationResponse(explanation.Outcome, explanation.Sentences));
            }
            catch (ModelBusyException)
            {
                return Problem(ApiTexts.ModelBusy, StatusCodes.Status429TooManyRequests);
            }
            catch (ModelUnavailableException exception)
            {
                // The type only: messages can repeat what was sent.
                app.Logger.LogWarning("The language model is not available: {Cause}", exception.InnerException?.GetType().Name);
                return Problem(ApiTexts.ModelUnavailable, StatusCodes.Status503ServiceUnavailable);
            }

            ProblemHttpResult Problem(string key, int statusCode) => TypedResults.Problem(texts[language][key], statusCode: statusCode);
        }).RequireRateLimiting(RateLimit);
    }

    // The replay holds the whole timeline, so the cut happens here, at the moment the analysis was made for.
    private static Brief BriefOf(IncidentReplay replay, IncidentAnalysis analysis) => new(
        $"{Clock(analysis.AsOfUtc)} UTC",
        [.. replay.Events.Where(e => e.TimestampUtc <= analysis.AsOfUtc).Select(e => new BriefEvidence(e.EvidenceId, Clock(e.TimestampUtc), e.Source, e.Message))],
        [.. analysis.Hypotheses.Select(hypothesis => new BriefHypothesis(
            hypothesis.Title,
            hypothesis.Status switch
            {
                HypothesisStatus.Supported => BriefStatus.Supported,
                HypothesisStatus.Contradicted => BriefStatus.RuledOut,
                _ => BriefStatus.Open,
            },
            hypothesis.SupportingEvidenceIds,
            hypothesis.ContradictingEvidenceIds))],
        analysis.MissingEvidence,
        [.. analysis.RecommendedSteps.Select(step => new BriefStep(step.Description, step.RequiresApproval, step.EvidenceIds))]);

    private static string Clock(DateTimeOffset timestamp) => timestamp.ToUniversalTime().ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture);
}
