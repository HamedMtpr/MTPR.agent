namespace MTPR.Agent.Core.Paths;

/// <summary>
/// Helpers that express repository paths in one portable form.
/// </summary>
internal static class RepositoryPath
{
    private static readonly string[] projectExtensions = [".csproj", ".fsproj", ".vbproj"];

    private static readonly string[] solutionExtensions = [".slnx", ".sln"];

    private static readonly string[] markdownExtensions = [".md", ".markdown"];

    private static readonly HashSet<string> toolDirectories =
        new([".git", ".vs", ".idea", "bin", "obj", "node_modules"], StringComparer.OrdinalIgnoreCase);

    public static string ToRelative(string root, string fullPath) =>
        Path.GetRelativePath(root, fullPath).Replace('\\', '/');

    public static string Resolve(string root, string directory, string reference) =>
        ToRelative(root, Path.GetFullPath(Path.Combine(directory, reference.Replace('\\', '/'))));

    public static bool IsInside(string root, string path)
    {
        var relative = Path.GetRelativePath(Path.GetFullPath(root), Path.GetFullPath(path));

        return relative != ".."
            && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal)
            && !Path.IsPathRooted(relative);
    }

    /// <summary>
    /// Determines whether a path relative to the workspace is a location, or lies below it. The location '.' is the whole workspace.
    /// </summary>
    public static bool IsAtOrBelow(string path, string location) =>
        location == "."
        || path.Equals(location, StringComparison.OrdinalIgnoreCase)
        || path.StartsWith($"{location}/", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Determines by its name whether a directory holds what tools wrote and not what people wrote:
    /// the data of Git and of editors, build output and installed packages.
    /// </summary>
    public static bool IsToolDirectory(string name) => toolDirectories.Contains(name);

    public static bool IsProject(string path) => hasExtension(path, projectExtensions);

    public static bool IsSolution(string path) => hasExtension(path, solutionExtensions);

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

    private static bool hasExtension(string path, string[] extensions) =>
        extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);
}
