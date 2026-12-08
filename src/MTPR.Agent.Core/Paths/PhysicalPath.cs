namespace MTPR.Agent.Core.Paths;

/// <summary>
/// Resolves the links in a directory path. A compiler records the physical location of a source file,
/// which differs from the path of the workspace when a directory above it is a link.
/// </summary>
internal static class PhysicalPath
{
    /// <returns>The directory with every link on its way replaced by the target of the link.</returns>
    public static string Resolve(string directory)
    {
        var resolved = Path.GetPathRoot(directory)!;

        foreach (var segment in directory[resolved.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
        {
            resolved = Path.Combine(resolved, segment);

            if (Directory.Exists(resolved) && Directory.ResolveLinkTarget(resolved, returnFinalTarget: true) is { } target)
            {
                // The target is written as a path of its own, which can lead through other links.
                resolved = Resolve(target.FullName);
            }
        }

        return resolved;
    }
}
