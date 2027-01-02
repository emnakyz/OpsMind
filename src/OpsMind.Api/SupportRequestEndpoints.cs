using System.Globalization;
using System.Text;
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
    private const int MaxNeighborDistance = 2;
    private const int MaxNeighborCharacters = 1_200;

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
            if (Clean(request.Title, SupportRequest.MaxTitleLength) is not { Length: > 0 and <= SupportRequest.MaxTitleLength } title
                || Clean(request.Description, SupportRequest.MaxDescriptionLength) is not { Length: > 0 and <= SupportRequest.MaxDescriptionLength } description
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

        requests.MapDelete("/{id:guid}", async Task<Results<NoContent, NotFound>> (
            Guid id, HttpContext context, ISupportRequests store, CancellationToken cancellationToken) =>
            await store.DeleteAsync(tenantOf(context), id, cancellationToken) ? TypedResults.NoContent() : TypedResults.NotFound());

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
                var proposal = await triager.ProposeAsync(request.Title, request.Description, cancellationToken);
                // Without a usable answer everything is "not stated", and a person fills it in.
                var kept = await store.ProposeAsync(tenant, id, SuggestionOf(proposal), cancellationToken);
                return await FindAsync(id, tenant, store, accounts, cancellationToken) switch
                {
                    null => TypedResults.NotFound(),
                    // Somebody was faster than the model.
                    { Decision: not null } when !kept => Problem(texts, context, ApiTexts.RequestDecided, StatusCodes.Status409Conflict),
                    { } current => TypedResults.Ok(current),
                };
            });
        }).RequireRateLimiting(AnswerEndpoint.RateLimit);

    // Nothing is kept: the plan is text to read, until tools and approvals exist (M10).
    private static void MapPlan(
        WebApplication app, RouteGroupBuilder requests, Func<HttpContext, TenantId> tenantOf, IReadOnlyDictionary<Language, Texts> texts,
        PartitionedRateLimiter<TenantId> searchSlots, PartitionedRateLimiter<TenantId> modelSlots)
    {
        // A plan asks the model up to twelve times. One at a time, so that two places always stay for short questions.
        var plans = new ConcurrencyLimiter(new ConcurrencyLimiterOptions { PermitLimit = 1 });

        requests.MapPost("/{id:guid}/plan", async Task<Results<Ok<PlanResponse>, NotFound, ProblemHttpResult>> (
            Guid id, HttpContext context, ISupportRequests store, IDocumentSearch search, IDocuments documents, IAccounts accounts, IPlanner planner, CancellationToken cancellationToken) =>
        {
            var tenant = tenantOf(context);
            var language = context.GetLanguage();
            if (await store.FindAsync(tenant, id, cancellationToken) is not { } request)
            {
                return TypedResults.NotFound();
            }

            var query = Start($"{request.Title} {request.Description}", MaxQueryCharacters);
            var searched = await SearchEndpoint.SearchAsync(app, searchSlots, search, accounts, tenant, query, texts[language], cancellationToken);
            if (searched.Result is not Ok<SearchResult> { Value: { } found })
            {
                return (ProblemHttpResult)searched.Result;
            }

            var hits = await WithNeighborsAsync(tenant, found.Results, documents, cancellationToken);
            using var turn = hits.Count == 0 ? null : plans.AttemptAcquire();
            using var slot = turn is { IsAcquired: true } ? modelSlots.AttemptAcquire(tenant) : null;
            if (turn is { IsAcquired: false } || slot is { IsAcquired: false })
            {
                return Problem(texts, context, ApiTexts.ModelBusy, StatusCodes.Status429TooManyRequests);
            }

            return await AskAsync<PlanResponse>(app, texts, context, async () =>
            {
                var plan = await planner.PlanAsync(request.Title, request.Description, [.. hits.Select(AnswerEndpoint.SourceOf)], language, cancellationToken);
                return TypedResults.Ok(new PlanResponse(plan.Outcome, plan.Steps, plan.Removed, AnswerEndpoint.Number(plan.Sources, hits), found.MeaningSearched));
            });
        }).RequireRateLimiting(AnswerEndpoint.RateLimit);
    }

    /// <summary>
    /// The best hit, the sections around it with the next ones first, and then the other hits. Search finds the section that describes the problem, while the steps
    /// are often in the next one. The best comes first, because the last sources are left out when there is no room.
    /// </summary>
    private static async Task<IReadOnlyList<SearchHit>> WithNeighborsAsync(
        TenantId tenant, IReadOnlyList<SearchHit> found, IDocuments documents, CancellationToken cancellationToken)
    {
        if (found is not [var best, ..])
        {
            return [];
        }

        var hits = found.Take(AnswerEndpoint.MaxSources).ToList();
        // Null when the document was deleted after the search.
        var sections = await documents.GetSectionsAsync(tenant, best.DocumentId, cancellationToken) ?? [];
        var around = sections
            .Where(section => section.Number != best.SectionNumber && Math.Abs(section.Number - best.SectionNumber) <= MaxNeighborDistance)
            .OrderBy(section => Math.Abs(section.Number - best.SectionNumber)).ThenByDescending(section => section.Number)
            // What was found in a section says more than its beginning.
            .SelectMany(section => hits.Where(hit => hit.DocumentId == best.DocumentId && hit.SectionNumber == section.Number)
                .DefaultIfEmpty(best with { SectionNumber = section.Number, Place = section.Place, Text = Start(section.Text, MaxNeighborCharacters) }))
            .ToList();

        return [best, .. around, .. hits.Except([best, .. around])];
    }

    private static string Start(string text, int characters) => string.Concat(text.EnumerateRunes().Take(characters));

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

    // What a reader cannot see must not be in a request either, because the model is given the text without it. Composed, as the model writes its quotes.
    // U+FFFE is no character, and Normalize refuses it. It also takes quadratic time for many marks in a row, so far too long texts never reach it.
    private static string? Clean(string? text, int maxLength) => text is null || text.Length > 2 * maxLength
        ? null
        : string.Concat(text.EnumerateRunes().Where(rune => rune.Value != 0xFFFE && Rune.GetUnicodeCategory(rune) != UnicodeCategory.Format)).Normalize().Trim();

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
