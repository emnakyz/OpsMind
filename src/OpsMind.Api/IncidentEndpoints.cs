using System.Globalization;
using Microsoft.AspNetCore.Http.HttpResults;
using OpsMind.BuildingBlocks;
using OpsMind.Modules.Incidents;

namespace OpsMind.Api;

internal static class IncidentEndpoints
{
    // ISO 8601 with an explicit offset. Default binding also accepts dates such as 01/02/2026, which clients read differently.
    private static readonly string[] _momentFormats = ["yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFzzz"];

    /// <param name="tenantOf">The tenant of the session or of the demo. Never read the tenant from the request.</param>
    public static void MapIncidentEndpoints(this WebApplication app, Func<HttpContext, TenantId> tenantOf, IReadOnlyDictionary<Language, Texts> texts)
    {
        var incidents = app.MapGroup("/api/v1/incidents");

        incidents.MapGet("/", (HttpContext context, IIncidentQueries queries) => queries.ListIncidents(tenantOf(context), context.GetLanguage()));

        incidents.MapGet("/{id}/replay", (string id, HttpContext context, IIncidentQueries queries) =>
            OkOrNotFound(queries.GetReplay(tenantOf(context), id, context.GetLanguage())));

        incidents.MapGet("/{id}/turning-points", (string id, HttpContext context, IIncidentQueries queries) =>
            OkOrNotFound(queries.GetTurningPoints(tenantOf(context), id, context.GetLanguage())));

        incidents.MapGet("/{id}/analysis", Results<Ok<IncidentAnalysis>, NotFound, ProblemHttpResult> (string id, string? at, HttpContext context, IIncidentQueries queries) =>
            TryParseMoment(at, out var moment)
                ? queries.GetAnalysis(tenantOf(context), id, moment, context.GetLanguage()) is { } analysis ? TypedResults.Ok(analysis) : TypedResults.NotFound()
                : TypedResults.Problem(texts[context.GetLanguage()][ApiTexts.InvalidMoment], statusCode: StatusCodes.Status400BadRequest));
    }

    public static bool TryParseMoment(string? at, out DateTimeOffset moment) =>
        DateTimeOffset.TryParseExact(at, _momentFormats, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out moment);

    private static Results<Ok<T>, NotFound> OkOrNotFound<T>(T? value)
        where T : class => value is null ? TypedResults.NotFound() : TypedResults.Ok(value);
}
