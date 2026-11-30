using MTPR.Agent.Core.Abstractions.Repositories;
using MTPR.Agent.Core.Paths;

namespace MTPR.Agent.Core.Scanners;

/// <summary>
/// Walks the file system and skips build output and tool directories.
/// </summary>
public sealed class RepositoryScanner : IRepositoryScanner
{
    private static readonly HashSet<string> ignoredDirectories =
        new([".git", ".vs", ".idea", "bin", "obj", "node_modules"], StringComparer.OrdinalIgnoreCase);

    /// <inheritdoc />
    public IReadOnlyList<string> Scan(string root)
    {
        List<string> files = [];

        collect(root, root, files);
        files.Sort(StringComparer.Ordinal);

        return files;
    }

    private static void collect(string root, string directory, List<string> files)
    {
        files.AddRange(Directory.EnumerateFiles(directory).Select(file => RepositoryPath.ToRelative(root, file)));

        var children = Directory.
            EnumerateDirectories(directory).
            Where(child => !ignoredDirectories.Contains(Path.GetFileName(child)));

        foreach (var child in children)
        {
            collect(root, child, files);
        }
    }
}
