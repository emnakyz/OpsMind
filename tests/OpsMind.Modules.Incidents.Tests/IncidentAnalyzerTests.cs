using OpsMind.BuildingBlocks;

namespace OpsMind.Modules.Incidents.Tests;

// Orderings that the demo data does not contain. Event times are minutes after the start of the incident.
public sealed class IncidentAnalyzerTests
{
    private const string Leak = "connection-leak-after-deployment";
    private const string PaymentGateway = "payment-gateway-degraded";

    private static readonly DateTimeOffset _start = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly Texts _texts = IncidentTexts.Load(DemoIncidentQueries.LoadIncidents())[Language.Default];

    [Theory]
    [InlineData(5)]
    [InlineData(0)]
    public void Deployment_that_is_not_older_than_every_symptom_is_not_blamed(int deployedAt)
    {
        var analysis = Analyze(
            (0, "db-pool-exhausted"),
            (1, "db-connections-held-idle"),
            (deployedAt, "deployment"),
            (10, "db-pool-usage-rising"));

        Assert.Equal(HypothesisStatus.Open, Status(analysis, Leak));
        Assert.Equal(AnalysisOutcome.InsufficientEvidence, analysis.Outcome);
        Assert.DoesNotContain(analysis.RecommendedSteps, step => step.ChangesSystem);
    }

    [Fact]
    public void Deployment_at_the_moment_of_the_first_symptom_is_not_blamed()
    {
        var analysis = Analyze(
            (0, "deployment"),
            (0, "db-pool-usage-rising"),
            (1, "db-pool-exhausted"),
            (2, "db-connections-held-idle"));

        Assert.Equal(HypothesisStatus.Open, Status(analysis, Leak));
    }

    [Theory]
    [InlineData(0, HypothesisStatus.Supported)] // before the outage
    [InlineData(6, HypothesisStatus.Contradicted)] // while the question was open
    [InlineData(10, HypothesisStatus.Contradicted)] // conflicts with the confirmation itself
    [InlineData(30, HypothesisStatus.Supported)] // after the recovery
    public void Healthy_probe_only_counts_while_the_question_is_open(int probedAt, HypothesisStatus expected)
    {
        var analysis = Analyze(
            (5, "payment-timeout"),
            (10, "payment-gateway-degraded"),
            (probedAt, "payment-probe-healthy"));

        Assert.Equal(expected, Status(analysis, PaymentGateway));
    }

    [Fact]
    public void Contradicted_hypothesis_never_leads_to_a_step_even_when_every_requirement_is_met()
    {
        var analysis = Analyze(
            (0, "deployment"),
            (1, "db-pool-usage-rising"),
            (2, "db-pool-exhausted"),
            (3, "db-connections-held-idle"),
            (4, "db-connections-held-by-batch-job"));

        Assert.Equal(HypothesisStatus.Contradicted, Status(analysis, Leak));
        Assert.Equal(AnalysisOutcome.InsufficientEvidence, analysis.Outcome);
        Assert.Empty(analysis.RecommendedSteps);
    }

    // The step's own evidence is complete, but the cause is not: the pool never ran out.
    [Fact]
    public void Open_hypothesis_never_leads_to_a_system_change()
    {
        var analysis = Analyze(
            (0, "deployment"),
            (1, "db-pool-usage-rising"),
            (2, "db-connections-held-idle"));

        Assert.Equal(HypothesisStatus.Open, Status(analysis, Leak));
        Assert.Contains(analysis.RecommendedSteps, step => step.Id == "compare-release-changes");
        Assert.DoesNotContain(analysis.RecommendedSteps, step => step.ChangesSystem);
    }

    [Fact]
    public void Recovery_before_the_rollback_does_not_replace_the_check_after_it()
    {
        var analysis = Analyze(
            (0, "deployment"),
            (1, "db-pool-usage-rising"),
            (2, "db-pool-exhausted"),
            (3, "db-connections-held-idle"),
            (4, "db-pool-recovered"),
            (5, "rollback"));

        Assert.Contains(analysis.RecommendedSteps, step => step.Id == "verify-pool-after-rollback");
    }

    [Fact]
    public void Turning_point_cites_only_the_evidence_that_belongs_to_the_hypothesis()
    {
        var turningPoint = Assert.Single(IncidentAnalyzer.FindTurningPoints(Record("INC-1", (0, "traffic-normal"), (0, "payment-timeout")), _texts));

        Assert.Equal(["INC-1-E1"], turningPoint.EvidenceIds);
    }

    [Fact]
    public void Incident_that_was_still_open_is_not_offered_as_a_past_incident()
    {
        var past = Record("INC-0", (-10, "payment-timeout"), (-9, "latency-high"), (20, "payment-gateway-degraded"));
        var current = Record("INC-1", (0, "payment-timeout"), (1, "latency-high"));

        Assert.Empty(IncidentAnalyzer.Analyze(current, [past, current], _start.AddMinutes(19), _texts).SimilarIncidents);
        Assert.Single(IncidentAnalyzer.Analyze(current, [past, current], _start.AddMinutes(20), _texts).SimilarIncidents);
    }

    [Fact]
    public void Signals_common_to_most_incidents_do_not_make_two_incidents_similar()
    {
        var past = Record("INC-0", (-10, "deployment"), (-9, "latency-high"), (-8, "http-5xx"));
        var current = Record("INC-1", (0, "deployment"), (1, "latency-high"), (2, "http-5xx"));

        Assert.Empty(IncidentAnalyzer.Analyze(current, [past, current], _start.AddMinutes(5), _texts).SimilarIncidents);
    }

    private static HypothesisStatus Status(IncidentAnalysis analysis, string hypothesisId) =>
        Assert.Single(analysis.Hypotheses, hypothesis => hypothesis.Id == hypothesisId).Status;

    private static IncidentAnalysis Analyze(params (int Minute, string Signal)[] events) =>
        IncidentAnalyzer.Analyze(Record("INC-1", events), [], _start.AddHours(1), _texts);

    private static IncidentRecord Record(string id, params (int Minute, string Signal)[] events)
    {
        var timeline = events
            .Select((e, index) => new TimelineEvent($"{id}-E{index}", _start.AddMinutes(e.Minute), TimelineEventKind.Log, "test", Severity.Info, e.Signal, [e.Signal]))
            .OrderBy(e => e.TimestampUtc)
            .ToList();

        return new IncidentRecord(
            Guid.NewGuid(),
            new IncidentSummary(id, "Test incident", "test-service", Severity.Info, timeline[0].TimestampUtc, timeline[^1].TimestampUtc),
            "Test cause",
            timeline);
    }
}
