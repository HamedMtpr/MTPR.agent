namespace MTPR.Agent.Core.Paths;

/// <summary>
/// Gives every place of a workspace one text, by which its path is compared: relative to the workspace, with '/' between the names, without
/// <c>.</c> and <c>..</c>, and with every name in the way in which the file system keeps it. Two ways to write a path are one place exactly when
/// their texts are equal, letter by letter. Everything that asks whether two targets of a build or of a test run are one, or whether a changed
/// file belongs to a target, asks here, so that no two answers differ.
/// </summary>
/// <remarks>
/// <para>
/// Whether two paths that differ only in the case of a letter are one place is decided by the file system of the workspace. A name that finds
/// nothing there stays as it is written, so another case of it is another place. The same holds for every name when the workspace is not known.
/// </para>
/// <para>
/// A link is a place of its own and not the one that it leads to: MSBuild finds what a project refers to from the path that it was given, so the
/// project behind a link can be another build. An empty path stays empty. It stands for what a command finds without a target, or for a place
/// that nobody knows, and it is no other path.
/// </para>
/// <para>
/// An object reads the names of a directory once, so its answers belong to one moment. Whoever asks again after a command ran takes a new one.
/// </para>
/// </remarks>
/// <param name="workspaceRoot">The root of the workspace, or <see langword="null"/> when it is not known.</param>
internal sealed class PathIdentity(string? workspaceRoot)
{
    private static readonly string unknownWorkspace = Path.GetFullPath("workspace", Path.GetPathRoot(Path.GetTempPath())!);

    private readonly string root = workspaceRoot is null ? unknownWorkspace : Path.GetFullPath(workspaceRoot);
    private readonly Dictionary<string, IReadOnlySet<string>> namesByDirectory = new(StringComparer.Ordinal);

    /// <param name="path">The path of a target or of a changed file, as somebody wrote it. A backslash separates two names on every system.</param>
    /// <returns>The text of the place. A path that no file can have stays as it is written.</returns>
    public string Of(string path)
    {
        if (path.Length == 0)
        {
            return path;
        }

        try
        {
            return OfPlace(Path.GetFullPath(RepositoryPath.WithSlashes(path), root));
        }
        catch (Exception exception) when (exception is ArgumentException or IOException)
        {
            return path;
        }
    }

    /// <param name="fullPath">The full path of a place, as the path policy of the workspace returns it.</param>
    /// <returns>The text of the place.</returns>
    public string OfPlace(string fullPath)
    {
        var relative = RepositoryPath.ToRelative(root, fullPath);

        // Nobody looks for a place outside of the workspace: on Windows the look alone would sign the user in to the server that a path names.
        if (workspaceRoot is null || !RepositoryPath.IsInside(root, fullPath))
        {
            return relative;
        }

        var directory = root;
        List<string> kept = [];

        foreach (var name in relative.Split('/'))
        {
            kept.Add(EntryName.AsKept(directory, name, namesIn(directory)));
            directory = Path.Join(directory, kept[^1]);
        }

        return string.Join('/', kept);
    }

    /// <param name="path">
    /// The full path of a file as a program reported it that ran in the workspace. The program can name the place behind a link that leads to the
    /// workspace, which is the same place.
    /// </param>
    /// <returns>The text of the place.</returns>
    public string OfReported(string path)
    {
        var place = Path.GetFullPath(path, root);

        if (!RepositoryPath.IsInside(root, place))
        {
            var physicalRoot = PhysicalPath.Resolve(root);

            if (RepositoryPath.IsInside(physicalRoot, place))
            {
                place = Path.GetFullPath(RepositoryPath.ToRelative(physicalRoot, place), root);
            }
        }

        return OfPlace(place);
    }

    /// <returns>Whether two ways to write a path name one place.</returns>
    public bool AreOne(string path, string other) => Of(path) == Of(other);

    /// <param name="place">The text of a place.</param>
    /// <returns>
    /// Whether the place is the workspace or lies in it. The text says so alone: the steps out of the workspace stand at its start, and a place on
    /// another drive or share is named by its full path.
    /// </returns>
    public static bool IsInWorkspace(string place) =>
        !Path.IsPathRooted(place) && place != ".." && !place.StartsWith("../", StringComparison.Ordinal);

    private IReadOnlySet<string> namesIn(string directory)
    {
        if (!namesByDirectory.TryGetValue(directory, out var names))
        {
            names = EntryName.ListIn(directory);
            namesByDirectory.Add(directory, names);
        }

        return names;
    }
}
