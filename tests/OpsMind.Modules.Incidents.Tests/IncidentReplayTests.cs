using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using OpsMind.BuildingBlocks;

namespace OpsMind.Modules.Incidents.Tests;

public sealed class IncidentReplayTests
{
    private const string MainIncident = "INC-2041";
    private const string Leak = "connection-leak-after-deployment";
    private const string PaymentGateway = "payment-gateway-degraded";

    private static readonly Language _language = Language.English;
    private static readonly TenantId _tenant = new(Guid.Parse("6f0f3b52-7c1e-4d0a-9a55-2f6c1b7e4d10"));
    private static readonly TenantId _otherTenant = new(Guid.Parse("b2d94c1e-3a68-4f57-8e21-90c7d5a3f682"));

    private readonly IIncidentQueries _queries = new ServiceCollection()
        .AddIncidentsModule()
        .BuildServiceProvider()
        .GetRequiredService<IIncidentQueries>();

    [Fact]
    public void Main_scenario_is_a_complete_ordered_timeline()
    {
        var replay = Replay(MainIncident);

        Assert.InRange(replay.Events.Count, 20, 30);
        Assert.Equal(replay.Events.OrderBy(e => e.TimestampUtc), replay.Events);
        Assert.Equal(Enum.GetValues<TimelineEventKind>(), replay.Events.Select(e => e.Kind).Distinct().Order());
        Assert.Equal(TimeSpan.FromMinutes(40), replay.Events[^1].TimestampUtc - replay.Events[0].TimestampUtc);
    }

    [Fact]
    public void Incidents_are_listed_newest_first_and_evidence_ids_are_unique()
    {
        var incidents = _queries.ListIncidents(_tenant, _language);
        var evidenceIds = incidents.SelectMany(incident => Replay(incident.Id).Events).Select(e => e.EvidenceId).ToList();

        Assert.Equal(6, incidents.Count);
        Assert.Equal(MainIncident, incidents[0].Id);
        Assert.Equal(incidents.OrderByDescending(incident => incident.StartedAtUtc), incidents);
        Assert.Distinct(evidenceIds);
    }

    [Fact]
    public void Turning_points_mark_when_each_hypothesis_changed_and_why()
    {
        var turningPoints = _queries.GetTurningPoints(_tenant, MainIncident, _language)!;

        Assert.Equal(
            [
                ("14:08", PaymentGateway, HypothesisStatus.Open, "INC-2041-E05"),
                ("14:12", Leak, HypothesisStatus.Open, "INC-2041-E08"),
                ("14:18", PaymentGateway, HypothesisStatus.Contradicted, "INC-2041-E12"),
                ("14:21", Leak, HypothesisStatus.Supported, "INC-2041-E14"),
            ],
            turningPoints.Select(point => (point.TimestampUtc.ToString("HH:mm", CultureInfo.InvariantCulture), point.HypothesisId, point.Status, point.EvidenceIds.Single())));
        Assert.Null(_queries.GetTurningPoints(_otherTenant, MainIncident, _language));
    }

    // Checked for every incident at every event timestamp and one tick before it, where an off-by-one would leak the next event.
    [Fact]
    public void Analysis_cites_only_evidence_that_exists_at_that_time()
    {
        var recordedAt = _queries.ListIncidents(_tenant, _language)
            .SelectMany(incident => Replay(incident.Id).Events)
            .ToDictionary(e => e.EvidenceId, e => e.TimestampUtc);

        foreach (var incident in _queries.ListIncidents(_tenant, _language))
        {
            var ownEvidence = Replay(incident.Id).Events.Select(e => e.EvidenceId).ToHashSet();

            foreach (var asOf in Replay(incident.Id).Events.SelectMany(e => new[] { e.TimestampUtc.AddTicks(-1), e.TimestampUtc }))
            {
                var analysis = Analyze(incident.Id, asOf);
                var ownCitations = OwnCitations(analysis).ToList();
                var pastCitations = analysis.SimilarIncidents.SelectMany(similar => similar.SharedSignals).SelectMany(shared => shared.PastEvidenceIds);

                Assert.All(ownCitations, id => Assert.Contains(id, ownEvidence));
                Assert.All(ownCitations.Concat(pastCitations), id => Assert.True(recordedAt[id] <= asOf, $"{id} is cited at {asOf:O}"));
            }
        }
    }

    [Fact]
    public void Before_the_first_event_there_is_nothing_to_say()
    {
        var analysis = Analyze(MainIncident, At("13:59"));

        Assert.Equal(AnalysisOutcome.InsufficientEvidence, analysis.Outcome);
        Assert.NotEmpty(analysis.MissingEvidence);
        Assert.Empty(analysis.Hypotheses);
        Assert.Empty(analysis.SimilarIncidents);
        Assert.Empty(analysis.RecommendedSteps);
    }

    // The last minute before the rule is met: the pool is exhausted, but nothing shows yet that connections are leaked.
    [Fact]
    public void Evidence_that_does_not_meet_the_rule_is_insufficient_and_says_what_is_missing()
    {
        var analysis = Analyze(MainIncident, At("14:20"));
        var leak = HypothesisById(analysis, Leak);

        Assert.Equal(AnalysisOutcome.InsufficientEvidence, analysis.Outcome);
        Assert.Equal(HypothesisStatus.Open, leak.Status);
        Assert.Equal(["Database session list showing connections held open without running a query"], leak.MissingEvidence);
        Assert.Equal(leak.MissingEvidence, analysis.MissingEvidence);
        Assert.DoesNotContain(analysis.RecommendedSteps, step => step.ChangesSystem);
    }

    [Fact]
    public void Insufficient_evidence_always_lists_missing_evidence_and_a_supported_cause_never_does()
    {
        foreach (var incident in _queries.ListIncidents(_tenant, _language))
        {
            foreach (var timelineEvent in Replay(incident.Id).Events)
            {
                var analysis = Analyze(incident.Id, timelineEvent.TimestampUtc);

                Assert.Equal(AnalysisMode.RuleBasedDemo, analysis.Mode);
                Assert.Equal(analysis.Outcome == AnalysisOutcome.InsufficientEvidence, analysis.MissingEvidence.Count > 0);
            }
        }
    }

    [Fact]
    public void Root_cause_is_supported_once_the_held_connections_are_seen()
    {
        var analysis = Analyze(MainIncident, At("14:21"));
        var leak = HypothesisById(analysis, Leak);

        Assert.Equal(AnalysisOutcome.CauseSupported, analysis.Outcome);
        Assert.Equal(Leak, Assert.Single(analysis.Hypotheses, h => h.Status == HypothesisStatus.Supported).Id);
        Assert.Equal(["INC-2041-E01", "INC-2041-E08", "INC-2041-E10", "INC-2041-E11", "INC-2041-E13", "INC-2041-E14"], leak.SupportingEvidenceIds);
        Assert.Empty(leak.ContradictingEvidenceIds);
        Assert.Equal(HypothesisStatus.Supported, HypothesisById(Analyze(MainIncident, At("14:40")), Leak).Status);
    }

    [Fact]
    public void Red_herring_leads_first_and_is_contradicted_later()
    {
        var early = Assert.Single(Analyze(MainIncident, At("14:09")).Hypotheses);
        var late = HypothesisById(Analyze(MainIncident, At("14:40")), PaymentGateway);

        Assert.Equal(PaymentGateway, early.Id);
        Assert.Equal(HypothesisStatus.Open, early.Status);
        Assert.Equal(["INC-2041-E05", "INC-2041-E06"], early.SupportingEvidenceIds);

        Assert.Equal(HypothesisStatus.Contradicted, late.Status);
        Assert.Equal(["INC-2041-E12", "INC-2041-E15"], late.ContradictingEvidenceIds);
    }

    [Fact]
    public void Same_payment_hypothesis_is_supported_when_the_gateway_really_was_down()
    {
        var analysis = AnalyzeAtEnd("INC-1920");

        Assert.Equal(HypothesisStatus.Supported, HypothesisById(analysis, PaymentGateway).Status);
    }

    [Fact]
    public void Deployment_after_the_first_symptom_is_not_evidence_for_the_leak()
    {
        var deployment = Assert.Single(Replay("INC-1958").Events, e => e.Kind == TimelineEventKind.Deployment);
        var leak = HypothesisById(Analyze("INC-1958", deployment.TimestampUtc), Leak);

        Assert.Equal(HypothesisStatus.Open, leak.Status);
        Assert.DoesNotContain(deployment.EvidenceId, leak.SupportingEvidenceIds);
        Assert.Contains("Deployment that happened before the connections started to rise", leak.MissingEvidence);
        Assert.Equal(HypothesisStatus.Contradicted, HypothesisById(AnalyzeAtEnd("INC-1958"), Leak).Status);
    }

    [Fact]
    public void Similar_incidents_list_the_signals_both_incidents_really_have()
    {
        var similarIncidents = AnalyzeAtEnd(MainIncident).SimilarIncidents;
        var signalsByEvidence = _queries.ListIncidents(_tenant, _language)
            .SelectMany(incident => Replay(incident.Id).Events)
            .ToDictionary(e => e.EvidenceId, e => e.Signals);

        // Most shared signals first; the expired certificate shares only an HTTP error rate and the full disk shares nothing.
        Assert.Equal(["INC-1873", "INC-1958", "INC-1920"], similarIncidents.Select(similar => similar.IncidentId));
        Assert.Equal(["latency-high", "payment-timeout"], similarIncidents[^1].SharedSignals.Select(shared => shared.Signal));

        foreach (var shared in similarIncidents.SelectMany(similar => similar.SharedSignals))
        {
            Assert.NotEmpty(shared.EvidenceIds);
            Assert.NotEmpty(shared.PastEvidenceIds);
            Assert.All(shared.EvidenceIds.Concat(shared.PastEvidenceIds), id => Assert.Contains(shared.Signal, signalsByEvidence[id]));
        }
    }

    [Fact]
    public void Similar_incidents_never_come_from_the_future()
    {
        // The oldest incident has the same cause as the main one, but at that time no later incident had happened.
        Assert.Empty(AnalyzeAtEnd("INC-1873").SimilarIncidents);
    }

    [Fact]
    public void Steps_that_change_a_system_require_approval_and_every_step_cites_evidence()
    {
        var supported = Analyze(MainIncident, At("14:21")).RecommendedSteps;
        var rollback = Assert.Single(supported, step => step.Id == "roll-back-release");

        Assert.True(rollback.ChangesSystem);
        Assert.Equal(["INC-2041-E01", "INC-2041-E14"], rollback.EvidenceIds);
        Assert.False(Assert.Single(supported, step => step.Id == "compare-release-changes").RequiresApproval);

        foreach (var incident in _queries.ListIncidents(_tenant, _language))
        {
            var steps = Replay(incident.Id).Events.SelectMany(e => Analyze(incident.Id, e.TimestampUtc).RecommendedSteps);

            Assert.All(steps, step =>
            {
                Assert.NotEmpty(step.EvidenceIds);
                Assert.Equal(step.ChangesSystem, step.RequiresApproval);
            });
        }
    }

    [Fact]
    public void Step_that_was_already_taken_is_no_longer_recommended()
    {
        Assert.DoesNotContain(Analyze(MainIncident, At("14:31")).RecommendedSteps, step => step.Id == "roll-back-release");
    }

    [Fact]
    public void Other_tenants_incident_looks_like_a_missing_one()
    {
        var foreignIncident = Assert.Single(_queries.ListIncidents(_otherTenant, _language)).Id;
        var asOf = At("14:40");

        Assert.DoesNotContain(_queries.ListIncidents(_tenant, _language), incident => incident.Id == foreignIncident);

        foreach (var (tenant, incidentId) in new[] { (_tenant, foreignIncident), (_tenant, "INC-0000"), (_otherTenant, MainIncident), (default, MainIncident) })
        {
            Assert.Null(_queries.GetReplay(tenant, incidentId, _language));
            Assert.Null(_queries.GetAnalysis(tenant, incidentId, asOf, _language));
        }

        // It has the same cause and was resolved earlier, so only the tenant filter keeps it out.
        Assert.DoesNotContain(Analyze(MainIncident, asOf).SimilarIncidents, similar => similar.IncidentId == foreignIncident);
        Assert.Empty(_queries.GetAnalysis(_otherTenant, foreignIncident, asOf, _language)!.SimilarIncidents);
        Assert.Empty(_queries.ListIncidents(new TenantId(Guid.NewGuid()), _language));
    }

    [Fact]
    public void Analysis_mode_is_readable_in_json_and_as_of_is_utc()
    {
        var analysis = Analyze(MainIncident, At("14:21").ToOffset(TimeSpan.FromHours(3)));

        Assert.Contains("\"RuleBasedDemo\"", JsonSerializer.Serialize(analysis), StringComparison.Ordinal);
        Assert.Equal(TimeSpan.Zero, analysis.AsOfUtc.Offset);
        Assert.Equal(AnalysisOutcome.CauseSupported, analysis.Outcome);
    }

    [Fact]
    public void Empty_tenant_id_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => new TenantId(Guid.Empty));
    }

    private static DateTimeOffset At(string time) =>
        new(new DateOnly(2026, 11, 17), TimeOnly.ParseExact(time, "HH:mm", CultureInfo.InvariantCulture), TimeSpan.Zero);

    private static Hypothesis HypothesisById(IncidentAnalysis analysis, string id) =>
        Assert.Single(analysis.Hypotheses, hypothesis => hypothesis.Id == id);

    private static IEnumerable<string> OwnCitations(IncidentAnalysis analysis) =>
    [
        .. analysis.Hypotheses.SelectMany(hypothesis => hypothesis.SupportingEvidenceIds.Concat(hypothesis.ContradictingEvidenceIds)),
        .. analysis.SimilarIncidents.SelectMany(similar => similar.SharedSignals).SelectMany(shared => shared.EvidenceIds),
        .. analysis.RecommendedSteps.SelectMany(step => step.EvidenceIds),
    ];

    private IncidentReplay Replay(string incidentId) => _queries.GetReplay(_tenant, incidentId, _language)!;

    private IncidentAnalysis Analyze(string incidentId, DateTimeOffset asOf) => _queries.GetAnalysis(_tenant, incidentId, asOf, _language)!;

    private IncidentAnalysis AnalyzeAtEnd(string incidentId) => Analyze(incidentId, Replay(incidentId).Incident.ResolvedAtUtc);
}
