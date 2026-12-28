using OpsMind.BuildingBlocks;

namespace OpsMind.Modules.Incidents;

internal static class IncidentTexts
{
    public const string NoKnownCause = "no-known-cause";

    public static string HypothesisTitle(string hypothesisId) => $"hypothesis.{hypothesisId}.title";

    public static string Requirement(string hypothesisId, string signal) => $"hypothesis.{hypothesisId}.requires.{signal}";

    public static string Step(string stepId) => $"step.{stepId}";

    public static string Signal(string signal) => $"signal.{signal}";

    public static string Role(string? role) => $"role.{role}";

    public static string IncidentTitle(string incidentId) => $"incident.{incidentId}.title";

    public static string IncidentCause(string incidentId) => $"incident.{incidentId}.cause";

    public static string EventMessage(string evidenceId) => $"event.{evidenceId}";

    public static IReadOnlyDictionary<Language, Texts> Load(IReadOnlyList<DemoIncident> incidents) =>
        Texts.LoadAll(typeof(IncidentTexts).Assembly, RequiredKeys(incidents));

    public static IReadOnlySet<string> RequiredKeys(IReadOnlyList<DemoIncident> incidents)
    {
        var events = incidents.SelectMany(incident => incident.Events).ToList();

        return new HashSet<string>(
        [
            NoKnownCause,
            .. HypothesisRules.All.Select(rule => HypothesisTitle(rule.Id)),
            .. HypothesisRules.All.SelectMany(rule => rule.Requirements.Select(signal => Requirement(rule.Id, signal))),
            .. HypothesisRules.All.SelectMany(rule => rule.Steps).Select(step => Step(step.Id)),
            .. incidents.SelectMany(incident => new[] { IncidentTitle(incident.Id), IncidentCause(incident.Id) }),
            .. events.Select(demoEvent => EventMessage(demoEvent.EvidenceId)),
            .. events.SelectMany(demoEvent => demoEvent.Signals).Select(Signal),
            .. events.Where(demoEvent => demoEvent.Source is null).Select(demoEvent => Role(demoEvent.Role)),
        ]);
    }
}
