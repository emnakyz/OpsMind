namespace OpsMind.Modules.Incidents;

/// <param name="BasedOn">Signals that must all be present; their events are the evidence the step cites.</param>
/// <param name="DoneWhen">Signals showing, once the step is possible, that it was already taken or is no longer needed.</param>
internal sealed record StepTemplate(string Id, bool ChangesSystem, string[] BasedOn, string[] DoneWhen);

/// <summary>A rule reads signals only. Its texts are in <see cref="IncidentTexts"/>, keyed by hypothesis, signal and step ID.</summary>
/// <param name="Trigger">The signal of the first symptom. The hypothesis does not exist before it is seen.</param>
/// <param name="FurtherRequirements">Signals needed, together with the trigger, before the hypothesis counts as supported.</param>
/// <param name="CauseSignal">The change that is blamed, if any. It only counts when it happened before the first symptom.</param>
/// <param name="AlsoSupports">Signals that strengthen the hypothesis but are not required.</param>
/// <param name="Contradicts">Signals that explain the symptoms differently. Each rules the hypothesis out on its own, whenever it is seen.</param>
/// <param name="ContradictsWhileOpen">
/// Signals that only describe the state at their own moment. They count from the trigger until the rule is met: a healthy probe before
/// the outage or after the recovery says nothing about the outage.
/// </param>
internal sealed record HypothesisRule(
    string Id,
    string Trigger,
    string[] FurtherRequirements,
    string? CauseSignal,
    string[] AlsoSupports,
    string[] Contradicts,
    string[] ContradictsWhileOpen,
    StepTemplate[] Steps)
{
    public IEnumerable<string> Requirements => [Trigger, .. FurtherRequirements];
}

internal static class HypothesisRules
{
    public static readonly IReadOnlyList<HypothesisRule> All =
    [
        new(
            Id: "connection-leak-after-deployment",
            Trigger: "db-pool-usage-rising",
            FurtherRequirements: ["deployment", "db-pool-exhausted", "db-connections-held-idle"],
            CauseSignal: "deployment",
            AlsoSupports: ["db-load-normal", "db-pool-recovered"],
            Contradicts: ["db-connections-held-by-batch-job"],
            ContradictsWhileOpen: [],
            Steps:
            [
                new(
                    "compare-release-changes",
                    ChangesSystem: false,
                    BasedOn: ["deployment", "db-pool-usage-rising"],
                    DoneWhen: []),
                new(
                    "inspect-database-sessions",
                    ChangesSystem: false,
                    BasedOn: ["db-pool-usage-rising"],
                    DoneWhen: ["db-connections-held-idle"]),
                new(
                    "roll-back-release",
                    ChangesSystem: true,
                    BasedOn: ["deployment", "db-connections-held-idle"],
                    DoneWhen: ["rollback"]),
                new(
                    "verify-pool-after-rollback",
                    ChangesSystem: false,
                    BasedOn: ["rollback"],
                    DoneWhen: ["db-pool-recovered"]),
                new(
                    "block-release",
                    ChangesSystem: true,
                    BasedOn: ["rollback", "db-connections-held-idle"],
                    DoneWhen: []),
            ]),
        new(
            Id: "payment-gateway-degraded",
            Trigger: "payment-timeout",
            FurtherRequirements: ["payment-gateway-degraded"],
            CauseSignal: null,
            AlsoSupports: [],
            Contradicts: ["payment-call-blocked-locally"],
            ContradictsWhileOpen: ["payment-probe-healthy"],
            Steps:
            [
                new(
                    "probe-payment-gateway",
                    ChangesSystem: false,
                    BasedOn: ["payment-timeout"],
                    DoneWhen: ["payment-gateway-degraded"]),
                new(
                    "queue-payments",
                    ChangesSystem: true,
                    BasedOn: ["payment-timeout", "payment-gateway-degraded"],
                    DoneWhen: ["payments-queued"]),
            ]),
    ];
}
