namespace OpsMind.ArchitectureTests.Support;

// Known-good and known-bad types used to prove that the rule engine really detects violations (see the non-vacuous test).
internal class FixtureForbiddenBase;

internal sealed class FixtureViolator : FixtureForbiddenBase;

internal sealed class FixtureCompliant;
