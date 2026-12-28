using OpsMind.BuildingBlocks;

namespace OpsMind.Modules.Incidents;

internal static class IncidentAnalyzer
{
    // One shared signal, such as an HTTP error rate, is common to unrelated incidents.
    private const int MinimumSharedSignals = 2;

    // Seen in most incidents whatever the cause, so on their own they do not make two incidents similar.
    private static readonly HashSet<string> _genericSignals = ["deployment", "http-5xx", "latency-high", "rollback", "service-recovered"];

    public static IncidentAnalysis Analyze(IncidentRecord record, IEnumerable<IncidentRecord> tenantIncidents, DateTimeOffset asOf, Texts texts)
    {
        // The only time cut: everything below sees this list and never the full timeline.
        var visible = record.Events.Where(timelineEvent => timelineEvent.TimestampUtc <= asOf).ToList();

        var evaluations = HypothesisRules.All.Select(rule => Evaluate(rule, visible, texts)).OfType<Evaluation>().ToList();
        var hypotheses = evaluations.Select(evaluation => evaluation.Hypothesis).ToList();
        var causeSupported = hypotheses.Exists(hypothesis => hypothesis.Status == HypothesisStatus.Supported);

        return new IncidentAnalysis(
            record.Incident.Id,
            asOf.ToUniversalTime(),
            AnalysisMode.RuleBasedDemo,
            causeSupported ? AnalysisOutcome.CauseSupported : AnalysisOutcome.InsufficientEvidence,
            hypotheses,
            causeSupported ? [] : FindMissingEvidence(hypotheses, texts),
            FindSimilar(record, visible, tenantIncidents, asOf, texts),
            [.. evaluations.SelectMany(evaluation => evaluation.Steps)]);
    }

    public static IReadOnlyList<TurningPoint> FindTurningPoints(IncidentRecord record, Texts texts)
    {
        var turningPoints = new List<TurningPoint>();
        var known = new Dictionary<string, HypothesisStatus>();

        foreach (var moment in record.Events.GroupBy(timelineEvent => timelineEvent.TimestampUtc))
        {
            foreach (var hypothesis in Analyze(record, [], moment.Key, texts).Hypotheses)
            {
                if (known.TryGetValue(hypothesis.Id, out var previous) && previous == hypothesis.Status)
                {
                    continue;
                }

                known[hypothesis.Id] = hypothesis.Status;
                var cited = hypothesis.SupportingEvidenceIds.Concat(hypothesis.ContradictingEvidenceIds).ToHashSet();
                turningPoints.Add(new TurningPoint(
                    moment.Key,
                    hypothesis.Id,
                    hypothesis.Title,
                    hypothesis.Status,
                    [.. moment.Select(timelineEvent => timelineEvent.EvidenceId).Where(cited.Contains)]));
            }
        }

        return turningPoints;
    }

    private static Evaluation? Evaluate(HypothesisRule rule, IReadOnlyList<TimelineEvent> visible, Texts texts)
    {
        var trigger = visible.FirstOrDefault(timelineEvent => timelineEvent.Signals.Contains(rule.Trigger));

        if (trigger is null)
        {
            return null;
        }

        // A change made after the first symptom cannot have caused it, so it is no evidence for this hypothesis.
        // The first symptom can be any required evidence, not only the trigger.
        var symptoms = rule.Requirements.Where(signal => signal != rule.CauseSignal).ToList();
        var firstSymptomAt = visible.First(timelineEvent => timelineEvent.Signals.Any(symptoms.Contains)).TimestampUtc;
        var relevant = visible
            .Where(timelineEvent => rule.CauseSignal is null
                || !timelineEvent.Signals.Contains(rule.CauseSignal)
                || timelineEvent.TimestampUtc < firstSymptomAt)
            .ToList();
        var signals = relevant.SelectMany(timelineEvent => timelineEvent.Signals).ToHashSet();

        var missing = rule.Requirements.Where(signal => !signals.Contains(signal)).Select(signal => texts[IncidentTexts.Requirement(rule.Id, signal)]).ToList();
        var metAt = missing.Count > 0 ? DateTimeOffset.MaxValue : rule.Requirements.Max(signal => FirstSeen(relevant, signal));
        var contradicting = EvidenceFor(
            relevant.Where(timelineEvent => timelineEvent.Signals.Any(rule.Contradicts.Contains)
                || (timelineEvent.TimestampUtc >= trigger.TimestampUtc && timelineEvent.TimestampUtc <= metAt)),
            [.. rule.Contradicts, .. rule.ContradictsWhileOpen]);
        var status = contradicting.Count > 0 ? HypothesisStatus.Contradicted
            : missing.Count > 0 ? HypothesisStatus.Open
            : HypothesisStatus.Supported;

        var hypothesis = new Hypothesis(
            rule.Id,
            texts[IncidentTexts.HypothesisTitle(rule.Id)],
            status,
            EvidenceFor(relevant, [.. rule.Requirements, .. rule.AlsoSupports]),
            contradicting,
            missing);

        // Changing a system is only proposed for a supported cause; an open hypothesis justifies looking, not acting.
        var steps = rule.Steps
            .Where(step => status == HypothesisStatus.Supported || (status == HypothesisStatus.Open && !step.ChangesSystem))
            .Where(step => step.BasedOn.All(signals.Contains) && !IsDone(step, relevant))
            .Select(step => new RecommendedStep(step.Id, rule.Id, texts[IncidentTexts.Step(step.Id)], EvidenceFor(relevant, step.BasedOn), step.ChangesSystem))
            .ToList();

        return new Evaluation(hypothesis, steps);
    }

    private static bool IsDone(StepTemplate step, List<TimelineEvent> relevant)
    {
        var possibleSince = step.BasedOn.Max(signal => FirstSeen(relevant, signal));

        return relevant.Exists(timelineEvent => timelineEvent.TimestampUtc >= possibleSince && timelineEvent.Signals.Any(step.DoneWhen.Contains));
    }

    private static DateTimeOffset FirstSeen(List<TimelineEvent> events, string signal) =>
        events.First(timelineEvent => timelineEvent.Signals.Contains(signal)).TimestampUtc;

    private static List<string> FindMissingEvidence(List<Hypothesis> hypotheses, Texts texts)
    {
        var open = hypotheses.Where(hypothesis => hypothesis.Status == HypothesisStatus.Open).ToList();

        if (open.Count > 0)
        {
            return [.. open.SelectMany(hypothesis => hypothesis.MissingEvidence).Distinct()];
        }

        return
        [
            texts[IncidentTexts.NoKnownCause],
            .. HypothesisRules.All
                .Where(rule => !hypotheses.Exists(hypothesis => hypothesis.Id == rule.Id))
                .Select(rule => texts[IncidentTexts.Requirement(rule.Id, rule.Trigger)]),
        ];
    }

    private static List<SimilarIncident> FindSimilar(
        IncidentRecord record,
        IReadOnlyList<TimelineEvent> visible,
        IEnumerable<IncidentRecord> tenantIncidents,
        DateTimeOffset asOf,
        Texts texts)
    {
        var signals = visible.SelectMany(timelineEvent => timelineEvent.Signals).Distinct().ToList();

        // An incident that was still open at that moment had no recorded cause to learn from.
        return tenantIncidents
            .Where(past => past.Incident.Id != record.Incident.Id && past.Incident.ResolvedAtUtc <= asOf)
            .OrderByDescending(past => past.Incident.ResolvedAtUtc)
            .Select(past => new SimilarIncident(
                past.Incident.Id,
                past.Incident.Title,
                past.RecordedCause,
                [
                    .. signals
                        .Select(signal => new SharedSignal(signal, texts[IncidentTexts.Signal(signal)], EvidenceFor(visible, [signal]), EvidenceFor(past.Events, [signal])))
                        .Where(shared => shared.PastEvidenceIds.Count > 0),
                ]))
            .Where(similar => similar.SharedSignals.Count >= MinimumSharedSignals
                && similar.SharedSignals.Any(shared => !_genericSignals.Contains(shared.Signal)))
            .OrderByDescending(similar => similar.SharedSignals.Count)
            .ToList();
    }

    private static List<string> EvidenceFor(IEnumerable<TimelineEvent> events, IReadOnlyCollection<string> signals) =>
        [.. events.Where(timelineEvent => timelineEvent.Signals.Any(signals.Contains)).Select(timelineEvent => timelineEvent.EvidenceId)];

    private sealed record Evaluation(Hypothesis Hypothesis, IReadOnlyList<RecommendedStep> Steps);
}
