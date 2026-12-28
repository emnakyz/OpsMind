using System.Globalization;
using Microsoft.AspNetCore.Http.HttpResults;
using OpsMind.BuildingBlocks;
using OpsMind.Modules.Incidents;

namespace OpsMind.Api;

internal static class IncidentEndpoints
{
    // ISO 8601 with an explicit offset. Default binding also accepts dates such as 01/02/2026, which clients read differently.
    private static readonly string[] _momentFormats = ["yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFzzz"];

    public static void MapIncidentEndpoints(this WebApplication app)
    {
        // shortcut: one fixed demo tenant from configuration, replace with the authenticated identity in M1. Never read the tenant from the request.
        var tenant = new TenantId(app.Configuration.GetValue<Guid>("Demo:TenantId"));
        var incidents = app.MapGroup("/api/v1/incidents");

        incidents.MapGet("/", (IIncidentQueries queries) => queries.ListIncidents(tenant));

        incidents.MapGet("/{id}/replay", (string id, IIncidentQueries queries) => OkOrNotFound(queries.GetReplay(tenant, id)));

        incidents.MapGet("/{id}/turning-points", (string id, IIncidentQueries queries) => OkOrNotFound(queries.GetTurningPoints(tenant, id)));

        incidents.MapGet("/{id}/analysis", Results<Ok<IncidentAnalysis>, NotFound, ProblemHttpResult> (string id, string? at, IIncidentQueries queries) =>
            DateTimeOffset.TryParseExact(at, _momentFormats, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var moment)
                ? queries.GetAnalysis(tenant, id, moment) is { } analysis ? TypedResults.Ok(analysis) : TypedResults.NotFound()
                : TypedResults.Problem("The query parameter 'at' must be an ISO 8601 timestamp with an offset.", statusCode: StatusCodes.Status400BadRequest));
    }

    private static Results<Ok<T>, NotFound> OkOrNotFound<T>(T? value)
        where T : class => value is null ? TypedResults.NotFound() : TypedResults.Ok(value);
}
