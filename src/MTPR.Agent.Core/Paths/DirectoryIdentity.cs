namespace MTPR.Agent.Core.Paths;

/// <summary>
/// Tells whether two paths name one directory. A directory has many paths: with a separator at the end, with <c>.</c> and <c>..</c>,
/// through a link, and in any case of its letters where the file system does not tell them apart. Where the file system does, two paths that
/// differ only in the case of a letter are two directories.
/// </summary>
/// <remarks>
/// The answer is that of the file system and not a rule of the operating system: macOS has drives of both kinds, and on Windows and Linux
/// even a single directory can differ from the others of its drive. A directory that is mounted at two places counts as two: a drive letter
/// for a directory of the network or of another drive, and a mount that shows a directory once more. So does one that a link on a share leads to
/// outside of the share: Windows knows it only by the name of the link.
/// </remarks>
public static class DirectoryIdentity
{
    /// <summary>
    /// Gets the identity of a directory: its path without links, with every name in the way in which the file system keeps it.
    /// </summary>
    /// <param name="path">A path of the directory.</param>
    /// <returns>
    /// A text that is the same for two paths, letter by letter, when they name one directory. For a path that leads to no directory it is
    /// the full path as it is written.
    /// </returns>
    public static string Of(string path)
    {
        var full = fullPathOf(path);

        try
        {
            return Find(full) ?? full;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Nobody gets to a directory by this path, so the path alone tells it from the others.
            return full;
        }
    }

    /// <summary>
    /// Finds a directory, and tells why nobody gets to it.
    /// </summary>
    /// <param name="path">A path of the directory.</param>
    /// <returns>The identity of the directory, or <see langword="null"/> when the path leads to no directory.</returns>
    /// <exception cref="IOException">The links of the path lead in a circle, or the drive cannot be read.</exception>
    /// <exception cref="UnauthorizedAccessException">The user may not follow a link of the path.</exception>
    public static string? Find(string path)
    {
        var place = PhysicalPath.Resolve(fullPathOf(path));

        // Windows takes a link for a directory also when its target is gone, so it is asked for the place behind the link.
        return Directory.Exists(place) ? asKept(place) : null;
    }

    private static string fullPathOf(string path) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));

    private static string asKept(string path)
    {
        var root = Path.GetPathRoot(path)!;

        // No directory lists its root, and the case of a drive letter or of the name of a share has no meaning.
        return path[root.Length..]
            .Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries)
            .Aggregate(root.ToUpperInvariant(), (parent, name) => Path.Combine(parent, EntryName.AsKept(parent, name, EntryName.ListIn(parent))));
    }
}
