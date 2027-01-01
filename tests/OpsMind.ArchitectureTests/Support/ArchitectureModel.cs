using System.Reflection;
using ArchUnitNET.Loader;
using Architecture = ArchUnitNET.Domain.Architecture;

namespace OpsMind.ArchitectureTests.Support;

internal static class ArchitectureModel
{
    public const string ApiName = "OpsMind.Api";
    public const string BuildingBlocksName = "OpsMind.BuildingBlocks";
    public const string IdentityName = "OpsMind.Modules.Identity";
    public const string IncidentsName = "OpsMind.Modules.Incidents";
    public const string TenancyName = "OpsMind.Modules.Tenancy";

    // The marker types are the compile-time anchor for each assembly; loading by assembly name string would survive a rename silently.
    public static readonly Assembly ApiAssembly = typeof(OpsMind.Api.AssemblyMarker).Assembly;
    public static readonly Assembly AiOrchestrationAssembly = typeof(OpsMind.Modules.AiOrchestration.AssemblyMarker).Assembly;
    public static readonly Assembly BuildingBlocksAssembly = typeof(OpsMind.BuildingBlocks.AssemblyMarker).Assembly;
    public static readonly Assembly DocumentsAssembly = typeof(OpsMind.Modules.Documents.AssemblyMarker).Assembly;
    public static readonly Assembly IdentityAssembly = typeof(OpsMind.Modules.Identity.AssemblyMarker).Assembly;
    public static readonly Assembly IncidentsAssembly = typeof(OpsMind.Modules.Incidents.AssemblyMarker).Assembly;
    public static readonly Assembly TenancyAssembly = typeof(OpsMind.Modules.Tenancy.AssemblyMarker).Assembly;

    // Declared before the lazy members below that use them: static initializers run in textual order.
    public static readonly IReadOnlyList<Assembly> ProductionAssemblies =
        [ApiAssembly, AiOrchestrationAssembly, BuildingBlocksAssembly, DocumentsAssembly, IdentityAssembly, IncidentsAssembly, TenancyAssembly];

    public static readonly IReadOnlyList<Assembly> ModuleAssemblies = [AiOrchestrationAssembly, DocumentsAssembly, IdentityAssembly, IncidentsAssembly, TenancyAssembly];

    private static readonly Lazy<Architecture> _loadedArchitecture = new(() =>
        new ArchLoader().LoadAssemblies([.. ProductionAssemblies]).Build());

    private static readonly Lazy<ReferenceGraph> _productionGraph = new(() =>
        ReferenceGraph.Build(ProductionAssemblies, SolutionLayout.LoadSourceProjects()));

    public static Architecture LoadedArchitecture => _loadedArchitecture.Value;

    public static ReferenceGraph ProductionGraph => _productionGraph.Value;

    public static string NameOf(Assembly assembly) => assembly.GetName().Name!;
}
