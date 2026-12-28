using System.Diagnostics.CodeAnalysis;

namespace MTPR.Agent.Core.Paths;

/// <summary>
/// Follows the links in a path to the place that it names. A compiler records the physical location of a source file,
/// which differs from the path of the workspace when a directory above it is a link, and a link inside a workspace can lead out of it.
/// </summary>
/// <remarks>
/// The links are followed one after the other, as the operating system does it: a <c>..</c> in the target of a link steps back from the place
/// that the links before it lead to. Windows knows some places only by the link that leads to them: what a link on a share names outside of its
/// share, and a drive without a letter. Such a link stays in the path, like the root of a drive of its own.
/// </remarks>
internal static class PhysicalPath
{
    // Windows follows 63 links on the way to one place, and Linux and macOS follow fewer.
    private const int maxLinks = 63;

    /// <returns>The path with every link on its way replaced by the target of the link. The parts that do not exist are kept.</returns>
    /// <exception cref="IOException">The links of the path lead in a circle.</exception>
    /// <exception cref="UnauthorizedAccessException">The user may not follow a link of the path.</exception>
    public static string Resolve(string path) => Resolve(path, targetOf);

    /// <param name="path">The full path.</param>
    /// <param name="targetAt">Gets the full target of the link that has a path, or <see langword="null"/> when no link has it.</param>
    public static string Resolve(string path, Func<string, string?> targetAt) => placeOf(path, targetAt).Path;

    /// <returns>Whether a path leads to a directory or to a place below it, once the links of both are followed.</returns>
    /// <exception cref="IOException">The links of a path lead in a circle.</exception>
    /// <exception cref="UnauthorizedAccessException">The user may not follow a link of a path.</exception>
    public static bool IsInside(string directory, string path) => IsInside(directory, path, targetOf);

    /// <param name="directory">The full path of the directory.</param>
    /// <param name="path">The full path.</param>
    /// <param name="targetAt">Gets the full target of the link that has a path, or <see langword="null"/> when no link has it.</param>
    public static bool IsInside(string directory, string path, Func<string, string?> targetAt)
    {
        var outer = placeOf(directory, targetAt);
        var inner = placeOf(path, targetAt);

        // A link that stays in the path lies inside the directory by its text and leads out of it, so the drives are compared first.
        return inner.Drive.Equals(outer.Drive, StringComparison.OrdinalIgnoreCase) && RepositoryPath.IsInside(outer.Path, inner.Path);
    }

    /// <summary>
    /// Completes the name of a place on a share. From the name that Windows gives for the place behind a link, .NET cuts the first four characters
    /// off, which leaves <c>UNC\server\share</c> of <c>\\?\UNC\server\share</c>: https://github.com/dotnet/runtime/issues/92128
    /// </summary>
    /// <returns>The path of the place on its share. A name that is complete is returned as it is.</returns>
    public static string Restored(string name) =>
        name.StartsWith(@"UNC\", StringComparison.Ordinal) ? @"\\" + name[4..] : name;

    private static Place placeOf(string path, Func<string, string?> targetAt)
    {
        var links = 0;

        return follow(path, targetAt, ref links);
    }

    private static Place follow(string path, Func<string, string?> targetAt, ref int links)
    {
        var root = Path.GetPathRoot(path)!;
        Place place = new(root, root);

        foreach (var name in path[root.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
        {
            place = place with { Path = Path.Combine(place.Path, name) };

            if (name is "." or "..")
            {
                // Every other name stays as it is: Windows takes a space and a period off the end of a name when it normalizes a path.
                place = place with { Path = Path.GetFullPath(place.Path) };
            }
            else if (targetAt(place.Path) is { } target)
            {
                if (++links > maxLinks)
                {
                    throw new IOException($"The links behind '{place.Path}' lead in a circle, or there are more than {maxLinks} of them.");
                }

                // The target is written as a path of its own, which can lead through other links.
                place = target == place.Path ? new(target, target) : follow(target, targetAt, ref links);
            }
        }

        return place;
    }

    private static string? targetOf(string path)
    {
        // Only the link itself is read, so the same object describes a file and a directory.
        FileInfo entry = new(path);

        return entry.LinkTarget is null ? null : fullTargetOf(entry);
    }

    // One branch runs on Windows and the other on Linux and macOS, so no single system runs both; the tests of each system check its own.
    [ExcludeFromCodeCoverage(Justification = "The branches of this method depend on the operating system that runs it.")]
    private static string fullTargetOf(FileInfo link)
    {
        if (!OperatingSystem.IsWindows())
        {
            // The steps back of the target stay in it, because they count from the place that the links before them lead to.
            return Path.Combine(link.DirectoryName!, link.LinkTarget!);
        }

        // The target of a link on a share is written as a path of the server, so Windows is asked for the name that the place has here.
        var name = Restored(link.ResolveLinkTarget(returnFinalTarget: true)!.ToString());

        // An incomplete name, as that of a drive without a letter, would count from the current directory.
        return Path.IsPathFullyQualified(name) ? Path.TrimEndingDirectorySeparator(Path.GetFullPath(name)) : link.FullName;
    }

    /// <param name="Path">The path without the links that could be followed.</param>
    /// <param name="Drive">The root of the path, or the last link that stays in it.</param>
    private readonly record struct Place(string Path, string Drive);
}
