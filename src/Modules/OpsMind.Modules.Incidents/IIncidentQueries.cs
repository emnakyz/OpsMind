using OpsMind.BuildingBlocks;

namespace OpsMind.Modules.Incidents;

/// <summary>
/// Read access to incidents. An incident of another tenant gives the same result as a missing one.
/// The language changes only the texts, never identifiers, evidence or conclusions.
/// </summary>
public interface IIncidentQueries
{
    /// <summary>Incidents of the tenant, newest first.</summary>
    IReadOnlyList<IncidentSummary> ListIncidents(TenantId tenantId, Language language);

    /// <summary>The incident with its full timeline in time order, or null when the tenant has no such incident.</summary>
    IncidentReplay? GetReplay(TenantId tenantId, string incidentId, Language language);

    /// <summary>
    /// The analysis as it could have been made at <paramref name="asOf"/>, using only evidence recorded up to and including that moment,
    /// or null when the tenant has no such incident.
    /// </summary>
    IncidentAnalysis? GetAnalysis(TenantId tenantId, string incidentId, DateTimeOffset asOf, Language language);

    /// <summary>The moments at which a hypothesis changed status, in time order, or null when the tenant has no such incident.</summary>
    IReadOnlyList<TurningPoint>? GetTurningPoints(TenantId tenantId, string incidentId, Language language);
}
