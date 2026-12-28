using System.Globalization;
using Microsoft.AspNetCore.Http.HttpResults;
using OpsMind.BuildingBlocks;
using OpsMind.Modules.Incidents;

namespace OpsMind.Api;

internal static class IncidentEndpoints
{
    private const string InvalidMoment = "analysis.invalid-moment";

    // ISO 8601 with an explicit offset. Default binding also accepts dates such as 01/02/2026, which clients read differently.
    private static readonly string[] _momentFormats = ["yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFzzz"];

    public static void MapIncidentEndpoints(this WebApplication app)
    {
        // shortcut: one fixed demo tenant from configuration, replace with the authenticated identity in M1. Never read the tenant from the request.
        var tenant = new TenantId(app.Configuration.GetValue<Guid>("Demo:TenantId"));
        var texts = Texts.LoadAll(typeof(IncidentEndpoints).Assembly, new HashSet<string> { InvalidMoment });
        var incidents = app.MapGroup("/api/v1/incidents");

        incidents.MapGet("/", (HttpContext context, IIncidentQueries queries) => queries.ListIncidents(tenant, context.GetLanguage()));

        incidents.MapGet("/{id}/replay", (string id, HttpContext context, IIncidentQueries queries) =>
            OkOrNotFound(queries.GetReplay(tenant, id, context.GetLanguage())));

        incidents.MapGet("/{id}/turning-points", (string id, HttpContext context, IIncidentQueries queries) =>
            OkOrNotFound(queries.GetTurningPoints(tenant, id, context.GetLanguage())));

        incidents.MapGet("/{id}/analysis", Results<Ok<IncidentAnalysis>, NotFound, ProblemHttpResult> (string id, string? at, HttpContext context, IIncidentQueries queries) =>
            DateTimeOffset.TryParseExact(at, _momentFormats, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var moment)
                ? queries.GetAnalysis(tenant, id, moment, context.GetLanguage()) is { } analysis ? TypedResults.Ok(analysis) : TypedResults.NotFound()
                : TypedResults.Problem(texts[context.GetLanguage()][InvalidMoment], statusCode: StatusCodes.Status400BadRequest));
    }

    private static Results<Ok<T>, NotFound> OkOrNotFound<T>(T? value)
        where T : class => value is null ? TypedResults.NotFound() : TypedResults.Ok(value);
}
