using System.Text.Json.Serialization;

namespace OpsMind.Modules.Incidents;

public sealed record IncidentSummary(
    string Id,
    string Title,
    string Service,
    Severity Severity,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset ResolvedAtUtc);

public sealed record IncidentReplay(IncidentSummary Incident, IReadOnlyList<TimelineEvent> Events);

/// <param name="Signals">Normalized facts carried by the event, for example <c>db-pool-exhausted</c>. The analysis reads these, not the message.</param>
public sealed record TimelineEvent(
    string EvidenceId,
    DateTimeOffset TimestampUtc,
    TimelineEventKind Kind,
    string Source,
    Severity Severity,
    string Message,
    IReadOnlyList<string> Signals);

/// <param name="MissingEvidence">What is still needed to support a cause; empty when the outcome is <see cref="AnalysisOutcome.CauseSupported"/>.</param>
public sealed record IncidentAnalysis(
    string IncidentId,
    DateTimeOffset AsOfUtc,
    AnalysisMode Mode,
    AnalysisOutcome Outcome,
    IReadOnlyList<Hypothesis> Hypotheses,
    IReadOnlyList<string> MissingEvidence,
    IReadOnlyList<SimilarIncident> SimilarIncidents,
    IReadOnlyList<RecommendedStep> RecommendedSteps);

public sealed record Hypothesis(
    string Id,
    string Title,
    HypothesisStatus Status,
    IReadOnlyList<string> SupportingEvidenceIds,
    IReadOnlyList<string> ContradictingEvidenceIds,
    IReadOnlyList<string> MissingEvidence);

/// <param name="RecordedCause">The cause written down when the past incident was closed.</param>
public sealed record SimilarIncident(
    string IncidentId,
    string Title,
    string RecordedCause,
    IReadOnlyList<SharedSignal> SharedSignals);

/// <param name="Label">Readable name of the signal in the requested language.</param>
/// <param name="EvidenceIds">Evidence in the analyzed incident.</param>
/// <param name="PastEvidenceIds">Evidence in the similar past incident.</param>
public sealed record SharedSignal(string Signal, string Label, IReadOnlyList<string> EvidenceIds, IReadOnlyList<string> PastEvidenceIds);

public sealed record RecommendedStep(
    string Id,
    string HypothesisId,
    string Description,
    IReadOnlyList<string> EvidenceIds,
    bool ChangesSystem)
{
    // Derived, so a step that changes a system can never be marked as safe to run without approval.
    public bool RequiresApproval => ChangesSystem;
}

[JsonConverter(typeof(JsonStringEnumConverter<Severity>))]
public enum Severity
{
    Info,
    Warning,
    Error,
    Critical,
}

[JsonConverter(typeof(JsonStringEnumConverter<TimelineEventKind>))]
public enum TimelineEventKind
{
    Alert,
    Log,
    Metric,
    Deployment,
    HumanAction,
    Resolution,
}

[JsonConverter(typeof(JsonStringEnumConverter<AnalysisMode>))]
public enum AnalysisMode
{
    /// <summary>Fixed rules over synthetic data. No language model is involved.</summary>
    RuleBasedDemo,
}

[JsonConverter(typeof(JsonStringEnumConverter<AnalysisOutcome>))]
public enum AnalysisOutcome
{
    InsufficientEvidence,

    /// <summary>At least one hypothesis has all the evidence its rule requires and nothing contradicts it.</summary>
    CauseSupported,
}

[JsonConverter(typeof(JsonStringEnumConverter<HypothesisStatus>))]
public enum HypothesisStatus
{
    Open,
    Supported,
    Contradicted,
}

/// <param name="EvidenceIds">The evidence that arrived at this moment and caused the change.</param>
public sealed record TurningPoint(
    DateTimeOffset TimestampUtc,
    string HypothesisId,
    string HypothesisTitle,
    HypothesisStatus Status,
    IReadOnlyList<string> EvidenceIds);
