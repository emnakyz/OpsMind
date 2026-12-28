using System.Text.Json;
using System.Text.Json.Serialization;
using OpsMind.BuildingBlocks;

namespace OpsMind.Modules.Incidents;

internal sealed record IncidentRecord(Guid TenantId, IncidentSummary Incident, string RecordedCause, IReadOnlyList<TimelineEvent> Events);

/// <summary>A synthetic incident without its texts, which <see cref="IncidentTexts"/> finds by incident and evidence ID.</summary>
internal sealed record DemoIncident(
    Guid TenantId,
    string Id,
    string Service,
    Severity Severity,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset ResolvedAtUtc,
    IReadOnlyList<DemoEvent> Events);

/// <param name="Source">The system that recorded the event. Null when a person did; then <paramref name="Role"/> is set.</param>
internal sealed record DemoEvent(
    string EvidenceId,
    DateTimeOffset TimestampUtc,
    TimelineEventKind Kind,
    Severity Severity,
    IReadOnlyList<string> Signals,
    string? Source = null,
    string? Role = null);

// shortcut: read-only synthetic incidents held in memory, replace when the module gets its own database tables.
internal sealed class DemoIncidentQueries : IIncidentQueries
{
    private static readonly JsonSerializerOptions _jsonOptions = new(JsonSerializerDefaults.Web)
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    private readonly IReadOnlyDictionary<Language, Texts> _texts;
    private readonly Dictionary<Language, List<IncidentRecord>> _incidents;

    public DemoIncidentQueries()
    {
        var incidents = LoadIncidents();
        _texts = IncidentTexts.Load(incidents);
        _incidents = _texts.ToDictionary(entry => entry.Key, entry => incidents.ConvertAll(incident => Translate(incident, entry.Value)));
    }

    public IReadOnlyList<IncidentSummary> ListIncidents(TenantId tenantId, Language language) =>
        [.. OfTenant(tenantId, language).Select(record => record.Incident).OrderByDescending(incident => incident.StartedAtUtc)];

    public IncidentReplay? GetReplay(TenantId tenantId, string incidentId, Language language) =>
        Find(tenantId, incidentId, language) is { } record ? new IncidentReplay(record.Incident, record.Events) : null;

    public IncidentAnalysis? GetAnalysis(TenantId tenantId, string incidentId, DateTimeOffset asOf, Language language) =>
        Find(tenantId, incidentId, language) is { } record
            ? IncidentAnalyzer.Analyze(record, OfTenant(tenantId, language), asOf, _texts[language])
            : null;

    public IReadOnlyList<TurningPoint>? GetTurningPoints(TenantId tenantId, string incidentId, Language language) =>
        Find(tenantId, incidentId, language) is { } record ? IncidentAnalyzer.FindTurningPoints(record, _texts[language]) : null;

    internal static List<DemoIncident> LoadIncidents()
    {
        using var stream = typeof(DemoIncidentQueries).Assembly.GetManifestResourceStream("demo-incidents.json")
            ?? throw new InvalidOperationException("The embedded resource demo-incidents.json is missing.");

        return JsonSerializer.Deserialize<List<DemoIncident>>(stream, _jsonOptions)
            ?? throw new InvalidOperationException("The embedded resource demo-incidents.json is empty.");
    }

    private static IncidentRecord Translate(DemoIncident incident, Texts texts) => new(
        incident.TenantId,
        new IncidentSummary(
            incident.Id,
            texts[IncidentTexts.IncidentTitle(incident.Id)],
            incident.Service,
            incident.Severity,
            incident.StartedAtUtc,
            incident.ResolvedAtUtc),
        texts[IncidentTexts.IncidentCause(incident.Id)],
        [
            .. incident.Events.OrderBy(demoEvent => demoEvent.TimestampUtc).Select(demoEvent => new TimelineEvent(
                demoEvent.EvidenceId,
                demoEvent.TimestampUtc,
                demoEvent.Kind,
                demoEvent.Source ?? texts[IncidentTexts.Role(demoEvent.Role)],
                demoEvent.Severity,
                texts[IncidentTexts.EventMessage(demoEvent.EvidenceId)],
                demoEvent.Signals)),
        ]);

    private IEnumerable<IncidentRecord> OfTenant(TenantId tenantId, Language language) =>
        _incidents[language].Where(record => record.TenantId == tenantId.Value);

    private IncidentRecord? Find(TenantId tenantId, string incidentId, Language language) =>
        OfTenant(tenantId, language).FirstOrDefault(record => record.Incident.Id == incidentId);
}
