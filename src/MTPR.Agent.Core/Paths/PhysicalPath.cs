namespace MTPR.Agent.Core.Paths;

/// <summary>
/// Resolves the links in a path. A compiler records the physical location of a source file,
/// which differs from the path of the workspace when a directory above it is a link, and a link inside a workspace can lead out of it.
/// </summary>
internal static class PhysicalPath
{
    /// <returns>The path with every link on its way replaced by the target of the link. The parts that do not exist are kept.</returns>
    public static string Resolve(string path)
    {
        var resolved = Path.GetPathRoot(path)!;

        foreach (var segment in path[resolved.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
        {
            resolved = Path.Combine(resolved, segment);

            // Only the link itself is read, so the same object describes a file and a directory.
            var entry = new FileInfo(resolved);

            if (entry.LinkTarget is not null)
            {
                // The target is written as a path of its own, which can lead through other links.
                resolved = Resolve(entry.ResolveLinkTarget(returnFinalTarget: true)!.FullName);
            }
        }

        return resolved;
    }
}
