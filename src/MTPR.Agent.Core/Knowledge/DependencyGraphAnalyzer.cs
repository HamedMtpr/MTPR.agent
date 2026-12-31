using MTPR.Agent.Core.Abstractions.Knowledge;
using MTPR.Agent.Core.Abstractions.Repositories;
using MTPR.Agent.Core.Models.Knowledge;
using MTPR.Agent.Core.Models.Repositories;
using MTPR.Agent.Core.Paths;

namespace MTPR.Agent.Core.Knowledge;

/// <summary>
/// Builds the dependency graph of a workspace from the project references in its project files.
/// The project files are read as they are written, without evaluating them.
/// </summary>
/// <param name="workspaceRoot">The absolute workspace root.</param>
/// <param name="scanner">Lists the files of the workspace.</param>
/// <param name="projectParser">Reads a project file.</param>
public sealed class DependencyGraphAnalyzer(
    string workspaceRoot,
    IRepositoryScanner scanner,
    IProjectParser projectParser) : IDependencyGraphAnalyzer
{
    private const int unordered = -1;

    private readonly string root = resolveRoot(workspaceRoot);

    /// <inheritdoc />
    public async Task<DependencyGraph> AnalyzeAsync(CancellationToken cancellationToken)
    {
        Dictionary<string, ProjectInfo> projects = new(StringComparer.Ordinal);
        PathIdentity places = new(root);

        foreach (var path in scanner.Scan(root).Where(RepositoryPath.IsProject))
        {
            var project = await projectParser.ParseAsync(root, path, cancellationToken);

            // A reference may be written in another case than the name of the file. Whether it still finds the project is up to the file system.
            projects[path] = project with { ProjectReferences = [.. project.ProjectReferences.Select(places.Of)] };
        }

        var paths = projects.Keys.Order(StringComparer.Ordinal).ToList();
        var dependencies = paths.ToDictionary(
            path => path,
            path => order(projects[path].ProjectReferences.Where(projects.ContainsKey)),
            StringComparer.Ordinal);
        var dependents = paths.ToDictionary(
            path => path,
            path => order(paths.Where(other => dependencies[other].Contains(path))),
            StringComparer.Ordinal);
        var layers = assignLayers(paths, dependencies);

        var nodes = paths
            .Select(path => toNode(projects[path], layers.GetValueOrDefault(path, unordered), dependencies, dependents, projects))
            .OrderBy(node => node.Layer == unordered ? int.MaxValue : node.Layer)
            .ThenBy(node => node.Path, StringComparer.Ordinal)
            .ToList();

        return new(nodes, findCycle([.. paths.Where(path => !layers.ContainsKey(path))], dependencies));
    }

    private static ProjectDependencies toNode(
        ProjectInfo project,
        int layer,
        Dictionary<string, IReadOnlyList<string>> dependencies,
        Dictionary<string, IReadOnlyList<string>> dependents,
        Dictionary<string, ProjectInfo> projects) =>
        new(
            project.Path,
            project.Name,
            project.IsTestProject,
            project.OutputType,
            project.TargetFrameworks,
            layer,
            dependencies[project.Path],
            dependents[project.Path],
            reach(project.Path, dependencies),
            reach(project.Path, dependents),
            order(project.ProjectReferences.Where(reference => !projects.ContainsKey(reference))),
            order(project.PackageReferences.Select(package => package.Name)));

    // A project gets its layer as soon as all its dependencies have one. Projects on a cycle, or behind one, never do.
    private static Dictionary<string, int> assignLayers(
        IReadOnlyList<string> paths,
        Dictionary<string, IReadOnlyList<string>> dependencies)
    {
        var layers = new Dictionary<string, int>(StringComparer.Ordinal);
        var progressed = true;

        while (progressed)
        {
            var ready = paths
                .Where(path => !layers.ContainsKey(path) && dependencies[path].All(layers.ContainsKey))
                .ToList();

            foreach (var path in ready)
            {
                layers[path] = dependencies[path].Select(dependency => layers[dependency] + 1).DefaultIfEmpty().Max();
            }

            progressed = ready.Count > 0;
        }

        return layers;
    }

    // Every project without a layer depends on another project without a layer, so following these dependencies must return to a visited project.
    private static IReadOnlyList<string> findCycle(
        IReadOnlyList<string> unorderedPaths,
        Dictionary<string, IReadOnlyList<string>> dependencies)
    {
        if (unorderedPaths.Count == 0)
        {
            return [];
        }

        List<string> visited = [];
        var current = unorderedPaths[0];

        while (!visited.Contains(current))
        {
            visited.Add(current);
            current = dependencies[current].First(unorderedPaths.Contains);
        }

        return [.. visited.Skip(visited.IndexOf(current)), current];
    }

    private static IReadOnlyList<string> reach(string start, Dictionary<string, IReadOnlyList<string>> edges)
    {
        var reached = new HashSet<string>(StringComparer.Ordinal);
        var pending = new Stack<string>(edges[start]);

        while (pending.TryPop(out var current))
        {
            if (reached.Add(current))
            {
                foreach (var next in edges[current])
                {
                    pending.Push(next);
                }
            }
        }

        // On a cycle a project reaches itself; it is not its own dependency.
        reached.Remove(start);

        return order(reached);
    }

    private static IReadOnlyList<string> order(IEnumerable<string> values) =>
        [.. values.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];

    private static string resolveRoot(string workspaceRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workspaceRoot);

        return Path.GetFullPath(workspaceRoot);
    }
}
