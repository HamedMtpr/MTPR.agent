namespace MTPR.Agent.Core.Paths;

/// <summary>
/// Helpers that express repository paths in one portable form.
/// </summary>
internal static class RepositoryPath
{
    private static readonly string[] projectExtensions = [".csproj", ".fsproj", ".vbproj"];

    private static readonly string[] solutionExtensions = [".slnx", ".sln"];

    private static readonly string[] sourceExtensions = [".cs", ".fs", ".vb"];

    private static readonly string[] markdownExtensions = [".md", ".markdown"];

    private static readonly HashSet<string> toolDirectories =
        new([".git", ".vs", ".idea", "bin", "obj", "node_modules"], StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Reads every backslash of a path as a separator. MSBuild does so on every system with the path of a project, so whatever names a target or
    /// comes from a project file is read like this. A file tool takes a path as its system does: on Linux and macOS a name can hold a backslash.
    /// </summary>
    public static string WithSlashes(string path) => path.Replace('\\', '/');

    /// <summary>
    /// Gets the way from a directory to a place, with '/' between the names: '.' for the directory itself, and first the steps out of the directory
    /// for a place that lies outside. No way leads to another drive or share, so a place there is named by its full path.
    /// </summary>
    /// <remarks>Where the two paths differ only in the case of a letter, the file system decides whether they still name one directory.</remarks>
    /// <param name="root">The path of the directory.</param>
    /// <param name="fullPath">The path of the place. What is not on the way to the directory stays as it is written.</param>
    public static string ToRelative(string root, string fullPath)
    {
        var steps = stepsOf(root);
        var others = stepsOf(fullPath);
        var shared = countShared(steps, others);
        string[] way = [.. steps.Skip(shared).Where(_ => shared > 0).Select(_ => ".."), .. others.Skip(shared)];

        return way.Length == 0 ? "." : string.Join('/', way).Replace(Path.DirectorySeparatorChar, '/');
    }

    public static string Resolve(string root, string directory, string reference) =>
        ToRelative(root, Path.GetFullPath(Path.Combine(directory, WithSlashes(reference))));

    /// <summary>
    /// Determines whether a path names a directory or a place below it. Where the two paths differ only in the case of a letter, the file system
    /// decides whether they still name one directory: next to the workspace <c>Project</c> there can be another directory <c>project</c>.
    /// </summary>
    /// <remarks>
    /// Links are not followed, and the file system is asked for no other place than a directory above the root. So nobody signs the user in to
    /// a server that a path names.
    /// </remarks>
    public static bool IsInside(string root, string path)
    {
        var steps = stepsOf(root);

        return countShared(steps, stepsOf(path)) == steps.Length;
    }

    /// <summary>
    /// Determines whether a path relative to the workspace is a location, or lies below it. The location '.' is the whole workspace.
    /// Both are written as the file system keeps them, so another case is another place.
    /// </summary>
    public static bool IsAtOrBelow(string path, string location) =>
        location == "." || path == location || path.StartsWith($"{location}/", StringComparison.Ordinal);

    /// <summary>
    /// Gets the directory of a path that has '/' between its names. It is empty for a path of one name.
    /// </summary>
    public static string DirectoryOf(string path) => path[..Math.Max(0, path.LastIndexOf('/'))];

    /// <summary>
    /// Determines by its name whether a directory holds what tools wrote and not what people wrote:
    /// the data of Git and of editors, build output and installed packages.
    /// </summary>
    public static bool IsToolDirectory(string name) => toolDirectories.Contains(name);

    public static bool IsProject(string path) => hasExtension(path, projectExtensions);

    public static bool IsSolution(string path) => hasExtension(path, solutionExtensions);

    /// <summary>
    /// Determines whether a path names a source file of a language that .NET compiles. The case of the extension has no meaning to a compiler,
    /// so <c>Order.CS</c> is one as well.
    /// </summary>
    public static bool IsSource(string path) => hasExtension(path, sourceExtensions);

    public static bool IsCSharpSource(string path) => hasExtension(path, [".cs"]);

    public static bool IsMarkdown(string path) => hasExtension(path, markdownExtensions);

    /// <summary>
    /// Determines whether a file lies in a directory of test code: a directory named <c>test</c> or <c>tests</c>, or one that ends with <c>.Tests</c>.
    /// </summary>
    public static bool IsTestPath(string path) =>
        Path.GetDirectoryName(path)!.Split('/', '\\').Any(segment =>
            segment.Equals("test", StringComparison.OrdinalIgnoreCase)
            || segment.Equals("tests", StringComparison.OrdinalIgnoreCase)
            || segment.EndsWith(".Tests", StringComparison.OrdinalIgnoreCase));

    // The drive or the share comes first, and it is empty where the system has neither. The names of the directories and of the place follow.
    private static string[] stepsOf(string path)
    {
        var full = Path.GetFullPath(path);
        var drive = Path.GetPathRoot(full)!;

        return
        [
            drive.TrimEnd(Path.DirectorySeparatorChar),
            .. full[drive.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries)
        ];
    }

    private static int countShared(string[] steps, string[] others) =>
        steps.Zip(others).TakeWhile((pair, index) => areOne(steps, index, pair.Second)).Count();

    // The case of a drive letter or of the name of a share has no meaning. Every other name is an entry of the directory that the names before lead to.
    private static bool areOne(string[] steps, int index, string other) =>
        index == 0
            ? steps[0].Equals(other, StringComparison.OrdinalIgnoreCase)
            : steps[index] == other || EntryName.AreOne(string.Join(Path.DirectorySeparatorChar, steps[..index]) + Path.DirectorySeparatorChar, steps[index], other);

    private static bool hasExtension(string path, string[] extensions) =>
        extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);
}
