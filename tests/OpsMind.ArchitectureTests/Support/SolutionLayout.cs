using System.Xml.Linq;

namespace OpsMind.ArchitectureTests.Support;

internal sealed record SourceProject(string Name, string RelativePath, IReadOnlyList<string> ProjectReferences);

// Reads the repository layout from disk. A ProjectReference that the C# compiler never uses leaves no trace in assembly metadata,
// so the csproj files are the only place where such a reference is visible.
internal static class SolutionLayout
{
    private const string SolutionFileName = "OpsMind.slnx";

    private static readonly Lazy<string> _rootDirectory = new(FindRootDirectory);

    public static string RootDirectory => _rootDirectory.Value;

    public static IReadOnlyList<SourceProject> LoadSourceProjects()
    {
        var sourceDirectory = Path.Combine(RootDirectory, "src");

        return Directory.EnumerateFiles(sourceDirectory, "*.csproj", SearchOption.AllDirectories)
            .Select(LoadProject)
            .OrderBy(project => project.Name, StringComparer.Ordinal)
            .ToList();
    }

    public static IReadOnlyList<string> LoadSolutionSourceProjectNames()
    {
        var document = XDocument.Load(Path.Combine(RootDirectory, SolutionFileName));

        return document.Descendants("Project")
            .Select(element => (string?)element.Attribute("Path"))
            .OfType<string>()
            .Select(path => path.Replace('\\', '/'))
            .Where(path => path.StartsWith("src/", StringComparison.Ordinal))
            .Select(ProjectName)
            .Order(StringComparer.Ordinal)
            .ToList();
    }

    private static SourceProject LoadProject(string projectFilePath)
    {
        var references = XDocument.Load(projectFilePath)
            .Descendants("ProjectReference")
            .Select(element => (string?)element.Attribute("Include"))
            .OfType<string>()
            .Select(ProjectName)
            .Order(StringComparer.Ordinal)
            .ToList();

        var relativePath = Path.GetRelativePath(RootDirectory, projectFilePath).Replace('\\', '/');

        return new SourceProject(ProjectName(projectFilePath), relativePath, references);
    }

    // ProjectReference paths use backslashes; normalize so the parsing also works on Linux CI.
    private static string ProjectName(string path) =>
        Path.GetFileNameWithoutExtension(path.Replace('\\', '/'));

    private static string FindRootDirectory()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, SolutionFileName)))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException($"Could not find {SolutionFileName} above {AppContext.BaseDirectory}.");
    }
}
