namespace OpsMind.Modules.Incidents;

internal sealed record EvidenceRequirement(string Signal, string Description);

/// <param name="BasedOn">Signals that must all be present; their events are the evidence the step cites.</param>
/// <param name="DoneWhen">Signals showing, once the step is possible, that it was already taken or is no longer needed.</param>
internal sealed record StepTemplate(string Id, string Description, bool ChangesSystem, string[] BasedOn, string[] DoneWhen);

/// <param name="Trigger">The first symptom. The hypothesis does not exist before it is seen.</param>
/// <param name="FurtherRequirements">Evidence needed, together with the trigger, before the hypothesis counts as supported.</param>
/// <param name="CauseSignal">The change that is blamed, if any. It only counts when it happened before the first symptom.</param>
/// <param name="AlsoSupports">Signals that strengthen the hypothesis but are not required.</param>
/// <param name="Contradicts">Signals that explain the symptoms differently. Each rules the hypothesis out on its own, whenever it is seen.</param>
/// <param name="ContradictsWhileOpen">
/// Signals that only describe the state at their own moment. They count from the trigger until the rule is met: a healthy probe before
/// the outage or after the recovery says nothing about the outage.
/// </param>
internal sealed record HypothesisRule(
    string Id,
    string Title,
    EvidenceRequirement Trigger,
    EvidenceRequirement[] FurtherRequirements,
    string? CauseSignal,
    string[] AlsoSupports,
    string[] Contradicts,
    string[] ContradictsWhileOpen,
    StepTemplate[] Steps)
{
    public IEnumerable<EvidenceRequirement> Requirements => [Trigger, .. FurtherRequirements];
}

internal static class HypothesisRules
{
    public static readonly IReadOnlyList<HypothesisRule> All =
    [
        new(
            Id: "connection-leak-after-deployment",
            Title: "A deployment introduced a database connection leak",
            Trigger: new("db-pool-usage-rising", "Metric showing that database connections in use keep rising"),
            FurtherRequirements:
            [
                new("deployment", "Deployment that happened before the connections started to rise"),
                new("db-pool-exhausted", "Log or metric showing that the connection pool ran out"),
                new("db-connections-held-idle", "Database session list showing connections held open without running a query"),
            ],
            CauseSignal: "deployment",
            AlsoSupports: ["db-load-normal", "db-pool-recovered"],
            Contradicts: ["db-connections-held-by-batch-job"],
            ContradictsWhileOpen: [],
            Steps:
            [
                new(
                    "compare-release-changes",
                    "Compare the database access code of the new release with the previous one.",
                    ChangesSystem: false,
                    BasedOn: ["deployment", "db-pool-usage-rising"],
                    DoneWhen: []),
                new(
                    "inspect-database-sessions",
                    "List the open database sessions by application and state.",
                    ChangesSystem: false,
                    BasedOn: ["db-pool-usage-rising"],
                    DoneWhen: ["db-connections-held-idle"]),
                new(
                    "roll-back-release",
                    "Roll back to the previous release.",
                    ChangesSystem: true,
                    BasedOn: ["deployment", "db-connections-held-idle"],
                    DoneWhen: ["rollback"]),
                new(
                    "verify-pool-after-rollback",
                    "Check that connections in use stay flat after the rollback.",
                    ChangesSystem: false,
                    BasedOn: ["rollback"],
                    DoneWhen: ["db-pool-recovered"]),
                new(
                    "block-release",
                    "Block the faulty release in the deployment pipeline until the leak is fixed.",
                    ChangesSystem: true,
                    BasedOn: ["rollback", "db-connections-held-idle"],
                    DoneWhen: []),
            ]),
        new(
            Id: "payment-gateway-degraded",
            Title: "The external payment gateway is slow or unavailable",
            Trigger: new("payment-timeout", "Log showing that calls to the payment gateway time out"),
            FurtherRequirements:
            [
                new("payment-gateway-degraded", "Independent confirmation, from a probe or the provider, that the payment gateway is degraded"),
            ],
            CauseSignal: null,
            AlsoSupports: [],
            Contradicts: ["payment-call-blocked-locally"],
            ContradictsWhileOpen: ["payment-probe-healthy"],
            Steps:
            [
                new(
                    "probe-payment-gateway",
                    "Probe the payment gateway from outside the affected service.",
                    ChangesSystem: false,
                    BasedOn: ["payment-timeout"],
                    DoneWhen: ["payment-gateway-degraded"]),
                new(
                    "queue-payments",
                    "Switch payments to the retry queue until the gateway recovers.",
                    ChangesSystem: true,
                    BasedOn: ["payment-timeout", "payment-gateway-degraded"],
                    DoneWhen: ["payments-queued"]),
            ]),
    ];
}
