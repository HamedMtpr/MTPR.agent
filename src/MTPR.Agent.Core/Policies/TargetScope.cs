using MTPR.Agent.Core.Paths;

namespace MTPR.Agent.Core.Policies;

/// <summary>
/// Decides which changed files a build target verifies.
/// Each file belongs to the projects in its nearest ancestor folder that contains a project file.
/// Project ownership is inferred from the nearest project directory.
/// </summary>
/// <param name="workspaceRoot">The absolute workspace root.</param>
/// <param name="coveredProjects">The project files the target builds, relative to the workspace root.</param>
/// <param name="solutionDirectory">The solution directory, or <see langword="null"/> for a project target.</param>
internal sealed class TargetScope(
    string workspaceRoot,
    IReadOnlyList<string> coveredProjects,
    string? solutionDirectory,
    IReadOnlySet<string>? compiledSources = null)
{
    private static readonly string virtualRoot =
        Path.GetFullPath("workspace", Path.GetPathRoot(Path.GetTempPath())!);

    private static readonly string[] verifiedExtensions =
    [
        ".cs", ".fs", ".vb", ".razor", ".cshtml", ".xaml", ".resx",
        ".csproj", ".fsproj", ".vbproj", ".props", ".targets", ".sln", ".slnx"
    ];

    private static readonly string[] compiledExtensions = [".cs", ".fs", ".vb"];

    public Task<IReadOnlyList<string>> FindUncoveredAsync(
        IEnumerable<string> paths,
        CancellationToken cancellationToken)
    {
        List<string> uncovered = [];

        foreach (var path in paths)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!isCovered(path))
            {
                uncovered.Add(path);
            }
        }

        return Task.FromResult<IReadOnlyList<string>>(uncovered);
    }

    private bool isCovered(string path)
    {
        if (path.Length == 0)
        {
            return false;
        }

        if (compiledSources is not null && compiledExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase))
        {
            return compiledSources.Contains(path.Replace('\\', '/'));
        }

        if (!verifiedExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase))
        {
            return true;
        }

        var owners = findOwners(path);
        if (owners.Count == 0)
        {
            return coversByFolder(path);
        }

        return owners.Any(owner => coveredProjects.Contains(owner, StringComparer.OrdinalIgnoreCase));
    }

    private List<string> findOwners(string path)
    {
        var directory = Path.GetDirectoryName(path.Replace('\\', '/'))!.Replace('\\', '/');

        while (true)
        {
            var fullDirectory = Path.Combine(workspaceRoot, directory);
            var owners = Directory.Exists(fullDirectory)
                ? Directory.
                    EnumerateFiles(fullDirectory).
                    Where(file => RepositoryPath.IsProject(file)).
                    Select(file => RepositoryPath.ToRelative(workspaceRoot, file)).
                    ToList()
                : [];

            if (owners.Count > 0 || directory.Length == 0)
            {
                return owners;
            }

            directory = Path.GetDirectoryName(directory)!.Replace('\\', '/');
        }
    }

    private bool coversByFolder(string path)
    {
        var directory = fullPath(Path.GetDirectoryName(path)!);

        return coveredProjects.Any(project => isInside(fullPath(path), fullPath(Path.GetDirectoryName(project)!)))
            || (solutionDirectory is not null && directory == fullPath(solutionDirectory));
    }

    private static bool isInside(string path, string directory) =>
        path.StartsWith(directory + Path.DirectorySeparatorChar, StringComparison.Ordinal);

    private static string fullPath(string path) =>
        Path.TrimEndingDirectorySeparator(Path.GetFullPath(path.Length > 0 ? path : ".", virtualRoot));
}
