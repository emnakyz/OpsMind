using System.Text.Json;
using System.Text.Json.Serialization;
using OpsMind.BuildingBlocks;

namespace OpsMind.Modules.Incidents;

internal sealed record IncidentRecord(Guid TenantId, IncidentSummary Incident, string RecordedCause, IReadOnlyList<TimelineEvent> Events);

// shortcut: read-only synthetic incidents held in memory, replace when the module gets its own database tables.
internal sealed class DemoIncidentQueries : IIncidentQueries
{
    private static readonly JsonSerializerOptions _jsonOptions = new(JsonSerializerDefaults.Web)
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    private readonly List<IncidentRecord> _incidents = Load();

    public IReadOnlyList<IncidentSummary> ListIncidents(TenantId tenantId) =>
        [.. OfTenant(tenantId).Select(record => record.Incident).OrderByDescending(incident => incident.StartedAtUtc)];

    public IncidentReplay? GetReplay(TenantId tenantId, string incidentId) =>
        Find(tenantId, incidentId) is { } record ? new IncidentReplay(record.Incident, record.Events) : null;

    public IncidentAnalysis? GetAnalysis(TenantId tenantId, string incidentId, DateTimeOffset asOf) =>
        Find(tenantId, incidentId) is { } record ? IncidentAnalyzer.Analyze(record, OfTenant(tenantId), asOf) : null;

    public IReadOnlyList<TurningPoint>? GetTurningPoints(TenantId tenantId, string incidentId) =>
        Find(tenantId, incidentId) is { } record ? IncidentAnalyzer.FindTurningPoints(record) : null;

    private IEnumerable<IncidentRecord> OfTenant(TenantId tenantId) =>
        _incidents.Where(record => record.TenantId == tenantId.Value);

    private IncidentRecord? Find(TenantId tenantId, string incidentId) =>
        OfTenant(tenantId).FirstOrDefault(record => record.Incident.Id == incidentId);

    private static List<IncidentRecord> Load()
    {
        using var stream = typeof(DemoIncidentQueries).Assembly.GetManifestResourceStream("demo-incidents.json")
            ?? throw new InvalidOperationException("The embedded resource demo-incidents.json is missing.");

        var records = JsonSerializer.Deserialize<List<IncidentRecord>>(stream, _jsonOptions)
            ?? throw new InvalidOperationException("The embedded resource demo-incidents.json is empty.");

        return [.. records.Select(record => record with { Events = [.. record.Events.OrderBy(timelineEvent => timelineEvent.TimestampUtc)] })];
    }
}
