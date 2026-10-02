using System.Reflection;

namespace OpsMind.ArchitectureTests.Support;

// Directed graph of OpsMind assemblies. Edges come from two sources that must be combined:
// csproj ProjectReference items (declared intent) and assembly metadata references (what the compiled code really uses).
internal sealed class ReferenceGraph
{
    private const string AssemblyPrefix = "OpsMind.";

    private readonly SortedDictionary<string, SortedSet<string>> _edges = new(StringComparer.Ordinal);
    private readonly Dictionary<(string From, string To), SortedSet<string>> _edgeSources = [];

    public IReadOnlyCollection<string> Nodes => _edges.Keys;

    public static ReferenceGraph Build(IEnumerable<Assembly> assemblies, IEnumerable<SourceProject> projects)
    {
        var graph = new ReferenceGraph();
        var projectList = projects.ToList();
        var knownProjects = projectList.Select(project => project.Name).ToHashSet(StringComparer.Ordinal);

        foreach (var project in projectList)
        {
            graph.AddNode(project.Name);

            foreach (var reference in project.ProjectReferences.Where(knownProjects.Contains))
            {
                graph.AddEdge(project.Name, reference, "csproj ProjectReference");
            }
        }

        foreach (var assembly in assemblies)
        {
            var name = assembly.GetName().Name!;
            graph.AddNode(name);

            var references = assembly.GetReferencedAssemblies()
                .Select(reference => reference.Name!)
                .Where(referenceName => referenceName.StartsWith(AssemblyPrefix, StringComparison.Ordinal) && referenceName != name);

            foreach (var reference in references)
            {
                graph.AddEdge(name, reference, "assembly metadata reference");
            }
        }

        return graph;
    }

    public static ReferenceGraph FromEdges(IEnumerable<(string From, string To)> edges)
    {
        var graph = new ReferenceGraph();

        foreach (var (from, to) in edges)
        {
            graph.AddEdge(from, to, "synthetic edge");
        }

        return graph;
    }

    public bool HasEdge(string from, string to) =>
        _edges.TryGetValue(from, out var targets) && targets.Contains(to);

    public string Describe(string from, string to) =>
        $"{from} -> {to} ({string.Join(", ", _edgeSources[(from, to)])})";

    // Depth-first search with an explicit "in progress" state; reaching an in-progress node again means a cycle.
    public IReadOnlyList<string>? FindCycle()
    {
        var state = new Dictionary<string, VisitState>(StringComparer.Ordinal);

        foreach (var node in _edges.Keys)
        {
            var cycle = Visit(node, state, []);

            if (cycle is not null)
            {
                return cycle;
            }
        }

        return null;
    }

    private IReadOnlyList<string>? Visit(string node, Dictionary<string, VisitState> state, List<string> path)
    {
        if (state.TryGetValue(node, out var current))
        {
            return current == VisitState.InProgress
                ? [.. path.Skip(path.IndexOf(node)), node]
                : null;
        }

        state[node] = VisitState.InProgress;
        path.Add(node);

        foreach (var next in _edges[node])
        {
            var cycle = Visit(next, state, path);

            if (cycle is not null)
            {
                return cycle;
            }
        }

        path.RemoveAt(path.Count - 1);
        state[node] = VisitState.Done;

        return null;
    }

    private void AddNode(string node)
    {
        if (!_edges.ContainsKey(node))
        {
            _edges[node] = new SortedSet<string>(StringComparer.Ordinal);
        }
    }

    private void AddEdge(string from, string to, string source)
    {
        AddNode(from);
        AddNode(to);
        _edges[from].Add(to);

        if (!_edgeSources.TryGetValue((from, to), out var sources))
        {
            sources = new SortedSet<string>(StringComparer.Ordinal);
            _edgeSources[(from, to)] = sources;
        }

        sources.Add(source);
    }

    private enum VisitState
    {
        InProgress,
        Done,
    }
}
