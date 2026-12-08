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

    private static readonly string[] inheritedFiles = ["Directory.Build.props", "Directory.Build.targets", "Directory.Packages.props"];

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
            var source = path.Replace('\\', '/');

            // A source file that was deleted or moved away cannot be compiled any more. A target that still compiles
            // the project that owned the file verifies that the code works without it.
            return compiledSources.Contains(source) || (!File.Exists(Path.Combine(workspaceRoot, source)) && isOwnedByBuiltProject(source));
        }

        if (!verifiedExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase))
        {
            return true;
        }

        return isInheritedByCoveredProject(path) || isOwnedByBuiltProject(path);
    }

    // MSBuild imports these files into every project in or below their folder, so a project of the target that lies there is built with them.
    private bool isInheritedByCoveredProject(string path) =>
        inheritedFiles.Contains(Path.GetFileName(path), StringComparer.OrdinalIgnoreCase)
        && coveredProjects.Any(project => isInside(fullPath(project), fullPath(Path.GetDirectoryName(path)!)));

    private bool isOwnedByBuiltProject(string path)
    {
        var owners = findOwners(path);

        return owners.Count == 0 ? coversByFolder(path) : owners.Any(isBuiltByTarget);
    }

    // A project is built by the target when it is one of its projects, or when the target compiles its sources as those of a referenced project.
    private bool isBuiltByTarget(string project) =>
        coveredProjects.Contains(project, StringComparer.OrdinalIgnoreCase) || (compiledSources is not null && compilesSourcesOf(project));

    // The target compiles a project when one of its compile items belongs to that project and not to a project in a folder below it.
    private bool compilesSourcesOf(string project)
    {
        var directory = Path.GetDirectoryName(project)!.Replace('\\', '/');

        return compiledSources!.Any(source =>
            (directory.Length == 0 || source.StartsWith($"{directory}/", StringComparison.OrdinalIgnoreCase))
            && findOwners(source).Contains(project, StringComparer.OrdinalIgnoreCase));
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
