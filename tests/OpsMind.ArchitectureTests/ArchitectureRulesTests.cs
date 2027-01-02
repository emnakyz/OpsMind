using System.Reflection;
using ArchUnitNET.Fluent;
using ArchUnitNET.Loader;
using ArchUnitNET.xUnitV3;
using OpsMind.ArchitectureTests.Support;
using static ArchUnitNET.Fluent.ArchRuleDefinition;

namespace OpsMind.ArchitectureTests;

// Every rule is checked on two independent layers that behave the same in Debug and Release:
//  1. the assembly reference graph (csproj ProjectReference + assembly metadata) catches any use of another assembly, including inside async methods;
//  2. ArchUnitNET inheritance/implementation rules (NotBeAssignableTo) read type declarations, not method bodies.
// ArchUnitNET's body-based NotDependOnAny is deliberately not used: in optimized builds it misses dependencies written inside async methods (TNG/ArchUnitNET#498).
public sealed class ArchitectureRulesTests
{
    [Fact]
    public void BuildingBlocks_does_not_depend_on_any_module()
    {
        AssertNoReferences(ArchitectureModel.BuildingBlocksName, ArchitectureModel.ModuleAssemblies);

        NoInheritanceFrom([ArchitectureModel.BuildingBlocksAssembly], ArchitectureModel.ModuleAssemblies)
            .Check(ArchitectureModel.LoadedArchitecture);
    }

    [Fact]
    public void Identity_does_not_depend_on_Tenancy()
    {
        AssertNoReferences(ArchitectureModel.IdentityName, [ArchitectureModel.TenancyAssembly]);

        NoInheritanceFrom([ArchitectureModel.IdentityAssembly], [ArchitectureModel.TenancyAssembly])
            .Check(ArchitectureModel.LoadedArchitecture);
    }

    [Fact]
    public void Tenancy_does_not_depend_on_Identity()
    {
        AssertNoReferences(ArchitectureModel.TenancyName, [ArchitectureModel.IdentityAssembly]);

        NoInheritanceFrom([ArchitectureModel.TenancyAssembly], [ArchitectureModel.IdentityAssembly])
            .Check(ArchitectureModel.LoadedArchitecture);
    }

    // The host is the composition root: it may use every module, and nothing may use it.
    [Fact]
    public void Nothing_depends_on_the_api_host()
    {
        var others = ArchitectureModel.ProductionAssemblies.Where(assembly => assembly != ArchitectureModel.ApiAssembly).ToList();

        foreach (var assembly in others)
        {
            AssertNoReferences(ArchitectureModel.NameOf(assembly), [ArchitectureModel.ApiAssembly]);
        }

        NoInheritanceFrom(others, [ArchitectureModel.ApiAssembly])
            .Check(ArchitectureModel.LoadedArchitecture);
    }

    [Fact]
    public void Assembly_reference_graph_has_no_cycles()
    {
        var cycle = ArchitectureModel.ProductionGraph.FindCycle();

        Assert.True(cycle is null, $"Reference cycle found: {string.Join(" -> ", cycle ?? [])}");
    }

    [Fact]
    public void Modules_depend_only_on_BuildingBlocks()
    {
        var graph = ArchitectureModel.ProductionGraph;

        foreach (var module in ArchitectureModel.ModuleAssemblies)
        {
            var moduleName = ArchitectureModel.NameOf(module);
            var otherProductionAssemblies = ArchitectureModel.ProductionAssemblies
                .Where(assembly => assembly != module && assembly != ArchitectureModel.BuildingBlocksAssembly)
                .ToList();

            var unexpected = graph.Nodes
                .Where(target => target != ArchitectureModel.BuildingBlocksName && graph.HasEdge(moduleName, target))
                .Select(target => graph.Describe(moduleName, target));

            Assert.Empty(unexpected);

            NoInheritanceFrom([module], otherProductionAssemblies)
                .Check(ArchitectureModel.LoadedArchitecture);
        }
    }

    // Accounts and tenants are security boundaries, and documents are untrusted: a new public type there is a decision, not an accident.
    [Fact]
    public void Modules_with_a_database_expose_only_their_contracts()
    {
        Assert.Equal(
            [
                "AssemblyMarker", "DocumentFailure", "DocumentInfo", "DocumentKind", "DocumentSection", "DocumentStatus", "DocumentsModule",
                "IDocumentSearch", "IDocuments", "ITextEmbedder", "SearchHit", "SearchMatch", "SearchResult", "SectionPlace", "UploadOutcome", "UploadResult",
            ],
            PublicTypesOf(ArchitectureModel.DocumentsAssembly));
        Assert.Equal(["Account", "AssemblyMarker", "IAccounts", "IdentityModule"], PublicTypesOf(ArchitectureModel.IdentityAssembly));
        Assert.Equal(
            [
                "AbilityToWork", "AffectedPeople", "AnalysisMode", "AnalysisOutcome", "AssemblyMarker", "Hypothesis", "HypothesisStatus", "IIncidentQueries",
                "ISupportRequests", "IncidentAnalysis", "IncidentReplay", "IncidentSummary", "IncidentsModule", "Priority", "RecommendedStep", "RequestCategory",
                "Severity", "SharedSignal", "SimilarIncident", "SupportRequest", "TimelineEvent", "TimelineEventKind", "Triage", "TriageDecision", "TriageSuggestion",
                "TurningPoint",
            ],
            PublicTypesOf(ArchitectureModel.IncidentsAssembly));
        Assert.Equal(["AssemblyMarker", "ITenants", "TenancyModule"], PublicTypesOf(ArchitectureModel.TenancyAssembly));

        static IEnumerable<string> PublicTypesOf(Assembly assembly) =>
            assembly.GetExportedTypes().Select(type => type.Name).Order(StringComparer.Ordinal);
    }

    // A rule that analyzes nothing passes silently. This test proves that the analyzed set is real and that the engine can fail.
    [Fact]
    public void Architecture_checks_are_not_vacuous()
    {
        // The analyzed assemblies must be exactly the src projects registered in the solution, so a new project cannot escape the rules.
        var registeredProjects = SolutionLayout.LoadSolutionSourceProjectNames();
        var projectsOnDisk = SolutionLayout.LoadSourceProjects().Select(project => project.Name);
        var analyzedAssemblies = ArchitectureModel.ProductionAssemblies.Select(ArchitectureModel.NameOf).Order(StringComparer.Ordinal);

        Assert.NotEmpty(registeredProjects);
        Assert.Equal(registeredProjects, projectsOnDisk);
        Assert.Equal(registeredProjects, analyzedAssemblies);

        // Every analyzed assembly must contain types, both for reflection and for ArchUnitNET.
        var loadedTypes = ArchitectureModel.LoadedArchitecture.Types.ToList();

        foreach (var assembly in ArchitectureModel.ProductionAssemblies)
        {
            Assert.NotEmpty(assembly.GetTypes());
            Assert.Contains(loadedTypes, type => type.FullName == $"{ArchitectureModel.NameOf(assembly)}.AssemblyMarker");
        }

        // Rule engine controls on known fixtures: a violation must be found, a compliant type must pass, an empty selection must fail.
        var fixtureArchitecture = new ArchLoader().LoadAssembly(typeof(FixtureViolator).Assembly).Build();

        var violating = Types().That().Are(typeof(FixtureViolator)).Should().NotBeAssignableTo(typeof(FixtureForbiddenBase));
        var compliant = Types().That().Are(typeof(FixtureCompliant)).Should().NotBeAssignableTo(typeof(FixtureForbiddenBase));
        var emptySelection = Types().That().ResideInNamespace("OpsMind.NoSuchNamespace").Should().NotBeAssignableTo(typeof(FixtureForbiddenBase));

        Assert.False(violating.HasNoViolations(fixtureArchitecture), "The rule engine did not detect a known violation.");
        Assert.True(compliant.HasNoViolations(fixtureArchitecture), "The rule engine rejected a compliant type.");
        Assert.False(emptySelection.HasNoViolations(fixtureArchitecture), "A rule over an empty set of types passed instead of failing.");

        // Cycle detector controls on synthetic graphs.
        Assert.NotNull(ReferenceGraph.FromEdges([("A", "B"), ("B", "C"), ("C", "A")]).FindCycle());
        Assert.Null(ReferenceGraph.FromEdges([("A", "B"), ("B", "C"), ("A", "C")]).FindCycle());
    }

    private static void AssertNoReferences(string from, IReadOnlyList<Assembly> forbiddenTargets)
    {
        var graph = ArchitectureModel.ProductionGraph;
        var violations = forbiddenTargets
            .Select(ArchitectureModel.NameOf)
            .Where(target => graph.HasEdge(from, target))
            .Select(target => graph.Describe(from, target));

        Assert.Empty(violations);
    }

    private static IArchRule NoInheritanceFrom(IReadOnlyList<Assembly> from, IReadOnlyList<Assembly> to) =>
        Types().That().ResideInAssembly(from[0], [.. from.Skip(1)])
            .Should().NotBeAssignableTo(Types().That().ResideInAssembly(to[0], [.. to.Skip(1)]));
}
