using MTPR.Agent.Core.Paths;

namespace MTPR.Agent.Core.Policies;

/// <summary>
/// Decides which changed files a build target verifies.
/// Each file belongs to the projects in its nearest ancestor folder that contains a project file.
/// Project ownership is inferred from the nearest project directory.
/// </summary>
/// <remarks>Every path is the text that <see cref="PathIdentity"/> gives to its place, so two places are compared letter by letter.</remarks>
/// <param name="workspaceRoot">The absolute workspace root.</param>
/// <param name="coveredProjects">The project files the target builds, relative to the workspace root.</param>
/// <param name="solutionDirectory">The solution directory, or <see langword="null"/> for a project target.</param>
/// <param name="compiledSources">The source files the target compiles, or <see langword="null"/> when nobody evaluated them.</param>
internal sealed class TargetScope(
    string workspaceRoot,
    IReadOnlyList<string> coveredProjects,
    string? solutionDirectory,
    IReadOnlySet<string>? compiledSources = null)
{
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
        if (path.Length == 0 || !PathIdentity.IsInWorkspace(path))
        {
            return false;
        }

        if (compiledSources is not null && compiledExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase))
        {
            // A source file that was deleted or moved away cannot be compiled any more. A target that still compiles
            // the project that owned the file verifies that the code works without it.
            return compiledSources.Contains(path) || (!File.Exists(Path.Combine(workspaceRoot, path)) && isOwnedByBuiltProject(path));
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
        && coveredProjects.Any(project => isIn(project, RepositoryPath.DirectoryOf(path)));

    private bool isOwnedByBuiltProject(string path)
    {
        var owners = findOwners(path);

        return owners.Count == 0 ? coversByFolder(path) : owners.Any(isBuiltByTarget);
    }

    // A project is built by the target when it is one of its projects, or when the target compiles its sources as those of a referenced project.
    private bool isBuiltByTarget(string project) =>
        coveredProjects.Contains(project) || (compiledSources is not null && compilesSourcesOf(project));

    // The target compiles a project when one of its compile items belongs to that project and not to a project in a folder below it.
    // An item outside of the workspace, such as one that a package brings, belongs to no project here.
    private bool compilesSourcesOf(string project)
    {
        var directory = RepositoryPath.DirectoryOf(project);

        return compiledSources!.Any(source => isIn(source, directory) && findOwners(source).Contains(project));
    }

    private List<string> findOwners(string path)
    {
        var directory = RepositoryPath.DirectoryOf(path);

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

            directory = RepositoryPath.DirectoryOf(directory);
        }
    }

    private bool coversByFolder(string path) =>
        coveredProjects.Any(project => isIn(path, RepositoryPath.DirectoryOf(project))) || RepositoryPath.DirectoryOf(path) == solutionDirectory;

    // The directory of a file in the root of the workspace is empty, and everything in the workspace lies in it.
    private static bool isIn(string path, string directory) =>
        directory.Length == 0 ? PathIdentity.IsInWorkspace(path) : path.StartsWith($"{directory}/", StringComparison.Ordinal);
}
