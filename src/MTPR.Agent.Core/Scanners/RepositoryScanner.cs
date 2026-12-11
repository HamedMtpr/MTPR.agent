using MTPR.Agent.Core.Abstractions.Repositories;
using MTPR.Agent.Core.Paths;

namespace MTPR.Agent.Core.Scanners;

/// <summary>
/// Walks the file system and skips build output, tool directories and links.
/// </summary>
public sealed class RepositoryScanner : IRepositoryScanner
{
    // A link is neither listed nor followed: it can lead out of the workspace, and what it names inside the workspace is listed at its own place.
    private static readonly EnumerationOptions withoutLinks = new()
    {
        AttributesToSkip = FileAttributes.ReparsePoint,
        IgnoreInaccessible = false
    };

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
        files.AddRange(Directory.EnumerateFiles(directory, "*", withoutLinks).Select(file => RepositoryPath.ToRelative(root, file)));

        var children = Directory.
            EnumerateDirectories(directory, "*", withoutLinks).
            Where(child => !RepositoryPath.IsToolDirectory(Path.GetFileName(child)));

        foreach (var child in children)
        {
            collect(root, child, files);
        }
    }
}
