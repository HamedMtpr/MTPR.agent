using MTPR.Agent.Core.Abstractions.Knowledge;
using MTPR.Agent.Core.Models.Knowledge;

namespace MTPR.Agent.Core.Knowledge;

/// <summary>
/// Describes the structure of a workspace from its dependency graph and its symbol index:
/// the projects in dependency order, and for every namespace its size, its projects and the namespaces it imports.
/// </summary>
/// <param name="graphAnalyzer">Builds the dependency graph of the projects.</param>
/// <param name="symbolIndex">Knows the declarations and the imports of the source files.</param>
public sealed class ArchitectureAnalyzer(IDependencyGraphAnalyzer graphAnalyzer, ISymbolIndex symbolIndex) : IArchitectureAnalyzer
{
    private const string executableOutputType = "Exe";

    private static readonly CodeSymbolKind[] typeKinds =
    [
        CodeSymbolKind.Class,
        CodeSymbolKind.Struct,
        CodeSymbolKind.Interface,
        CodeSymbolKind.Record,
        CodeSymbolKind.RecordStruct,
        CodeSymbolKind.Enum,
        CodeSymbolKind.Delegate
    ];

    /// <inheritdoc />
    public async Task<ArchitectureOverview> AnalyzeAsync(CancellationToken cancellationToken)
    {
        var graph = await graphAnalyzer.AnalyzeAsync(cancellationToken);
        var snapshot = await symbolIndex.GetSnapshotAsync(cancellationToken);
        var names = graph.Projects.ToDictionary(project => project.Path, project => project.Name, StringComparer.Ordinal);

        // Types in the global namespace belong to no namespace and are left out.
        var declarations = snapshot.Files
            .SelectMany(file => file.Symbols
                .Where(symbol => typeKinds.Contains(symbol.Kind) && symbol.Namespace.Length > 0)
                .Select(symbol => (symbol.Namespace, File: file)))
            .ToList();
        var known = declarations.Select(declaration => declaration.Namespace).ToHashSet(StringComparer.Ordinal);

        var namespaces = declarations
            .GroupBy(declaration => declaration.Namespace, StringComparer.Ordinal)
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .Select(group => toSummary(
                group.Key,
                group.Count(),
                [.. group.Select(declaration => ownerOf(declaration.File.Path, graph.Projects)).OfType<ProjectDependencies>().Distinct()],
                order(group.SelectMany(declaration => declaration.File.Usings).Where(used => used != group.Key && known.Contains(used)))))
            .ToList();

        var projects = graph.Projects
            .Select(project => new ProjectArchitecture(
                project.Name,
                project.Path,
                kindOf(project),
                project.TargetFrameworks,
                project.Layer,
                [.. project.Dependencies.Select(dependency => names[dependency])],
                project.Packages))
            .ToList();

        return new(projects, namespaces, [.. graph.Cycle.Select(path => names[path])]);
    }

    private static NamespaceSummary toSummary(string name, int types, IReadOnlyList<ProjectDependencies> owners, IReadOnlyList<string> uses) =>
        new(
            name,
            types,
            order(owners.Select(owner => owner.Name)),
            uses,
            owners.Count > 0 && owners.All(owner => owner.IsTestProject));

    private static string kindOf(ProjectDependencies project)
    {
        if (project.IsTestProject)
        {
            return "test";
        }

        return project.OutputType.Equals(executableOutputType, StringComparison.OrdinalIgnoreCase) ? "executable" : "library";
    }

    // A file belongs to the project in its nearest ancestor directory that contains a project file.
    private static ProjectDependencies? ownerOf(string file, IReadOnlyList<ProjectDependencies> projects) =>
        projects
            .Select(project => (Project: project, Directory: directoryOf(project.Path)))
            .Where(candidate => candidate.Directory.Length == 0 || file.StartsWith($"{candidate.Directory}/", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(candidate => candidate.Directory.Length)
            .Select(candidate => candidate.Project)
            .FirstOrDefault();

    private static string directoryOf(string path) => path[..Math.Max(0, path.LastIndexOf('/'))];

    private static IReadOnlyList<string> order(IEnumerable<string> values) =>
        [.. values.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
}
