using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Http.HttpResults;
using OpsMind.BuildingBlocks;
using OpsMind.Modules.AiOrchestration;
using OpsMind.Modules.Documents;
using OpsMind.Modules.Identity;
using OpsMind.Modules.Incidents;

namespace OpsMind.Api;

internal sealed record NewSupportRequest(string? Title, string? Description);

/// <param name="Category">Required, while the other two can stay open.</param>
internal sealed record TriageRequest(RequestCategory? Category, AffectedPeople? Affected, AbilityToWork? Work);

/// <param name="Removed">How many steps the review took out. They may have been needed.</param>
/// <param name="Sources">Exactly what the model was given, also without a plan. Empty when the search found nothing.</param>
/// <param name="MeaningSearched">False when only words were searched.</param>
internal sealed record PlanResponse(
    [property: JsonConverter(typeof(JsonStringEnumConverter<ExplanationOutcome>))] ExplanationOutcome Outcome,
    IReadOnlyList<PlannedStep> Steps,
    int Removed,
    IReadOnlyList<AnswerResponseSource> Sources,
    bool MeaningSearched);

/// <summary>Support requests of a tenant (ADR 0013). Mapped only with accounts.</summary>
internal static class SupportRequestEndpoints
{
    public const string RateLimit = "support-request";

    // As long as a typed search can be.
    private const int MaxQueryCharacters = 300;

    /// <param name="app">The host.</param>
    /// <param name="tenantOf">The tenant of the session. Never read the tenant from the request.</param>
    /// <param name="texts">The texts of the host.</param>
    /// <param name="searchSlots">Shared by everything that searches.</param>
    /// <param name="modelSlots">Shared by everything that asks the language model. Null without one; then people sort the requests alone.</param>
    public static void MapSupportRequestEndpoints(
        this WebApplication app, Func<HttpContext, TenantId> tenantOf, IReadOnlyDictionary<Language, Texts> texts,
        PartitionedRateLimiter<TenantId> searchSlots, PartitionedRateLimiter<TenantId>? modelSlots)
    {
        var requests = app.MapGroup("/api/v1/requests");

        requests.MapGet("/", async (HttpContext context, ISupportRequests store, IAccounts accounts, CancellationToken cancellationToken) =>
        {
            var tenant = tenantOf(context);
            return await AddNamesAsync(await store.ListAsync(tenant, cancellationToken), tenant, accounts, cancellationToken);
        });

        requests.MapGet("/{id:guid}", async Task<Results<Ok<SupportRequest>, NotFound>> (
            Guid id, HttpContext context, ISupportRequests store, IAccounts accounts, CancellationToken cancellationToken) =>
            await FindAsync(id, tenantOf(context), store, accounts, cancellationToken) is { } request ? TypedResults.Ok(request) : TypedResults.NotFound());

        requests.MapPost("/", async Task<Results<Created<SupportRequest>, ProblemHttpResult>> (
            NewSupportRequest request, HttpContext context, ISupportRequests store, IAccounts accounts, CancellationToken cancellationToken) =>
        {
            var tenant = tenantOf(context);
            if (request.Title?.Trim() is not { Length: > 0 and <= SupportRequest.MaxTitleLength } title
                || request.Description?.Trim() is not { Length: > 0 and <= SupportRequest.MaxDescriptionLength } description
                || title.Any(char.IsControl) || description.Any(character => char.IsControl(character) && character is not ('\n' or '\r' or '\t')))
            {
                return Problem(texts, context, ApiTexts.RequestInvalid, StatusCodes.Status400BadRequest);
            }

            return await store.CreateAsync(tenant, context.User.FindUserId(), title, description, cancellationToken) is { } created
                ? TypedResults.Created($"/api/v1/requests/{created.Id}", (await AddNamesAsync([created], tenant, accounts, cancellationToken))[0])
                : Problem(texts, context, ApiTexts.RequestQuotaExceeded, StatusCodes.Status409Conflict);
        }).RequireRateLimiting(RateLimit);

        requests.MapPut("/{id:guid}/decision", async Task<Results<Ok<SupportRequest>, NotFound, ProblemHttpResult>> (
            Guid id, TriageRequest decision, HttpContext context, ISupportRequests store, IAccounts accounts, CancellationToken cancellationToken) =>
        {
            // JSON can also carry numbers that no name belongs to.
            if (decision.Category is not { } category || !Enum.IsDefined(category)
                || (decision.Affected is { } affected && !Enum.IsDefined(affected)) || (decision.Work is { } work && !Enum.IsDefined(work)))
            {
                return Problem(texts, context, ApiTexts.RequestInvalidDecision, StatusCodes.Status400BadRequest);
            }

            var tenant = tenantOf(context);
            return await store.DecideAsync(tenant, id, context.User.FindUserId(), new Triage(category, decision.Affected, decision.Work), cancellationToken)
                && await FindAsync(id, tenant, store, accounts, cancellationToken) is { } decided ? TypedResults.Ok(decided) : TypedResults.NotFound();
        });

        if (modelSlots is not null)
        {
            MapProposal(app, requests, tenantOf, texts, modelSlots);
            MapPlan(app, requests, tenantOf, texts, searchSlots, modelSlots);
        }
    }

    private static void MapProposal(
        WebApplication app, RouteGroupBuilder requests, Func<HttpContext, TenantId> tenantOf, IReadOnlyDictionary<Language, Texts> texts,
        PartitionedRateLimiter<TenantId> modelSlots) =>
        requests.MapPost("/{id:guid}/proposal", async Task<Results<Ok<SupportRequest>, NotFound, ProblemHttpResult>> (
            Guid id, HttpContext context, ISupportRequests store, IAccounts accounts, ITriager triager, CancellationToken cancellationToken) =>
        {
            var tenant = tenantOf(context);
            if (await store.FindAsync(tenant, id, cancellationToken) is not { } request)
            {
                return TypedResults.NotFound();
            }

            if (request.Decision is not null)
            {
                return Problem(texts, context, ApiTexts.RequestDecided, StatusCodes.Status409Conflict);
            }

            using var slot = modelSlots.AttemptAcquire(tenant);
            if (!slot.IsAcquired)
            {
                return Problem(texts, context, ApiTexts.ModelBusy, StatusCodes.Status429TooManyRequests);
            }

            return await AskAsync<SupportRequest>(app, texts, context, async () =>
            {
                // Without a usable answer everything is "not stated", and a person fills it in.
                var proposal = await triager.ProposeAsync(request.Title, request.Description, cancellationToken);
                if (!await store.ProposeAsync(tenant, id, SuggestionOf(proposal), cancellationToken))
                {
                    // Somebody was faster than the model.
                    return Problem(texts, context, ApiTexts.RequestDecided, StatusCodes.Status409Conflict);
                }

                return await FindAsync(id, tenant, store, accounts, cancellationToken) is { } proposed ? TypedResults.Ok(proposed) : TypedResults.NotFound();
            });
        }).RequireRateLimiting(AnswerEndpoint.RateLimit);

    // Nothing is kept: the plan is text to read, until tools and approvals exist (M10).
    private static void MapPlan(
        WebApplication app, RouteGroupBuilder requests, Func<HttpContext, TenantId> tenantOf, IReadOnlyDictionary<Language, Texts> texts,
        PartitionedRateLimiter<TenantId> searchSlots, PartitionedRateLimiter<TenantId> modelSlots) =>
        requests.MapPost("/{id:guid}/plan", async Task<Results<Ok<PlanResponse>, NotFound, ProblemHttpResult>> (
            Guid id, HttpContext context, ISupportRequests store, IDocumentSearch search, IAccounts accounts, IPlanner planner, CancellationToken cancellationToken) =>
        {
            var tenant = tenantOf(context);
            var language = context.GetLanguage();
            if (await store.FindAsync(tenant, id, cancellationToken) is not { } request)
            {
                return TypedResults.NotFound();
            }

            var query = string.Concat($"{request.Title} {request.Description}".EnumerateRunes().Take(MaxQueryCharacters));
            var searched = await SearchEndpoint.SearchAsync(app, searchSlots, search, accounts, tenant, query, texts[language], cancellationToken);
            if (searched.Result is not Ok<SearchResult> { Value: { } found })
            {
                return (ProblemHttpResult)searched.Result;
            }

            var hits = found.Results.Take(AnswerEndpoint.MaxSources).ToList();
            using var slot = hits.Count == 0 ? null : modelSlots.AttemptAcquire(tenant);
            if (slot is { IsAcquired: false })
            {
                return Problem(texts, context, ApiTexts.ModelBusy, StatusCodes.Status429TooManyRequests);
            }

            return await AskAsync<PlanResponse>(app, texts, context, async () =>
            {
                var plan = await planner.PlanAsync(request.Title, request.Description, [.. hits.Select(AnswerEndpoint.SourceOf)], language, cancellationToken);
                return TypedResults.Ok(new PlanResponse(plan.Outcome, plan.Steps, plan.Removed, AnswerEndpoint.Number(plan.Sources, hits), found.MeaningSearched));
            });
        }).RequireRateLimiting(AnswerEndpoint.RateLimit);

    private static async Task<Results<Ok<T>, NotFound, ProblemHttpResult>> AskAsync<T>(
        WebApplication app, IReadOnlyDictionary<Language, Texts> texts, HttpContext context, Func<Task<Results<Ok<T>, NotFound, ProblemHttpResult>>> ask)
    {
        try
        {
            return await ask();
        }
        catch (ModelBusyException)
        {
            return Problem(texts, context, ApiTexts.ModelBusy, StatusCodes.Status429TooManyRequests);
        }
        catch (ModelUnavailableException exception)
        {
            // The type only: messages can repeat what was sent.
            app.Logger.LogWarning("The language model is not available: {Cause}", exception.InnerException?.GetType().Name);
            return Problem(texts, context, ApiTexts.RequestModelUnavailable, StatusCodes.Status503ServiceUnavailable);
        }
    }

    // The modules do not know each other. A test keeps the names of their choices equal.
    private static TriageSuggestion SuggestionOf(TriageProposal? proposal) => new(
        proposal?.Category is { } category ? Enum.Parse<RequestCategory>(category.Value.ToString()) : null, proposal?.Category?.Quote,
        proposal?.Affected is { } affected ? Enum.Parse<AffectedPeople>(affected.Value.ToString()) : null, proposal?.Affected?.Quote,
        proposal?.Work is { } work ? Enum.Parse<AbilityToWork>(work.Value.ToString()) : null, proposal?.Work?.Quote);

    private static async Task<SupportRequest?> FindAsync(
        Guid id, TenantId tenant, ISupportRequests store, IAccounts accounts, CancellationToken cancellationToken) =>
        await store.FindAsync(tenant, id, cancellationToken) is { } request ? (await AddNamesAsync([request], tenant, accounts, cancellationToken))[0] : null;

    private static async Task<IReadOnlyList<SupportRequest>> AddNamesAsync(
        IReadOnlyList<SupportRequest> requests, TenantId tenant, IAccounts accounts, CancellationToken cancellationToken)
    {
        var names = await accounts.GetDisplayNamesAsync(tenant, cancellationToken);
        return [.. requests.Select(request => request with
        {
            Author = NameOf(request.AuthorId),
            Decision = request.Decision is { } decision ? decision with { DecidedBy = NameOf(decision.UserId) } : null,
        })];

        string? NameOf(Guid? user) => user is { } id ? names.GetValueOrDefault(id) : null;
    }

    private static ProblemHttpResult Problem(IReadOnlyDictionary<Language, Texts> texts, HttpContext context, string key, int statusCode) =>
        TypedResults.Problem(texts[context.GetLanguage()][key], statusCode: statusCode);
}
