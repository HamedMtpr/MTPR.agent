using System.IO.Enumeration;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Paths;

namespace MTPR.Agent.Core.Tools;

/// <summary>
/// Searches the text files under a workspace directory for lines containing a query. Links are not followed,
/// and the directories below it that tools write, such as build output, are left out.
/// </summary>
/// <param name="pathPolicy">Confines the search to the workspace.</param>
/// <param name="canRead">Decides for every file whether the search may read it; every file is read when omitted.</param>
public sealed class SearchFilesTool(IPathPolicy pathPolicy, Func<string, bool>? canRead = null) : ITool
{
    private const int maxMatches = 100;
    private const long maxFileBytes = 1_000_000;

    // A link is neither read nor followed: it can lead out of the workspace, and what it names inside the workspace is found at its own place.
    // Hidden files are searched. Outside of Windows every name that starts with a dot counts as hidden, which is how the settings
    // of a repository are named: its workflows, its editor settings and its ignore rules.
    private static readonly EnumerationOptions searchedEntries = new()
    {
        RecurseSubdirectories = true,
        IgnoreInaccessible = true,
        AttributesToSkip = FileAttributes.System | FileAttributes.ReparsePoint
    };

    /// <inheritdoc />
    public ToolDefinition Definition { get; } = new(
        "search_files",
        "Searches text files for lines containing the query (case-insensitive). Returns 'path:line: text'. "
        + "Directories that tools write, such as bin, obj, node_modules and .git, are left out; name one as the path to search it.",
        ToolJson.Schema(
            """
            {
              "type": "object",
              "properties": {
                "query": { "type": "string" },
                "path": { "type": "string" }
              },
              "required": ["query"],
              "additionalProperties": false
            }
            """));

    /// <inheritdoc />
    public async Task<ToolResult> ExecuteAsync(ToolCall call, CancellationToken cancellationToken)
    {
        var query = ToolJson.GetString(call.Arguments, "query");
        var root = pathPolicy.Resolve(ToolJson.GetOptionalString(call.Arguments, "path", "."));

        if (!Directory.Exists(root))
        {
            throw new DirectoryNotFoundException($"Directory not found: {root}");
        }

        List<string> matches = [];

        foreach (var file in enumerateFiles(root))
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!await collectMatchesAsync(root, file, query, matches, cancellationToken))
            {
                matches.Add("(results truncated)");
                break;
            }
        }

        var content = matches.Count == 0 ? "No matches." : string.Join('\n', matches);

        return new(call.Id, ToolStatus.Succeeded, content);
    }

    // Build output repeats every source file in generated files, and the data of Git and installed packages are no sources either.
    // A search that reads them returns the same hit several times and reaches its limit before it reaches the sources.
    // They are not entered at all, so a large directory of packages costs no time. The directory that the search starts in is always searched.
    private IEnumerable<string> enumerateFiles(string root) =>
        new FileSystemEnumerable<string>(root, (ref FileSystemEntry entry) => entry.ToFullPath(), searchedEntries)
        {
            ShouldIncludePredicate = (ref FileSystemEntry entry) => !entry.IsDirectory,
            ShouldRecursePredicate = (ref FileSystemEntry entry) => !RepositoryPath.IsToolDirectory(entry.FileName.ToString()),
        }.
            Where(file => new FileInfo(file).Length <= maxFileBytes).
            Where(file => canRead is null || canRead(file)).
            Order(StringComparer.Ordinal);

    /// <returns><see langword="false"/> when the match limit was reached.</returns>
    private static async Task<bool> collectMatchesAsync(
        string root,
        string file,
        string query,
        List<string> matches,
        CancellationToken cancellationToken)
    {
        var lines = await File.ReadAllLinesAsync(file, cancellationToken);

        if (lines.Any(line => line.Contains('\0')))
        {
            return true;
        }

        var name = Path.GetRelativePath(root, file).Replace(Path.DirectorySeparatorChar, '/');

        for (var index = 0; index < lines.Length; index++)
        {
            if (!lines[index].Contains(query, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (matches.Count >= maxMatches)
            {
                return false;
            }

            matches.Add($"{name}:{index + 1}: {lines[index].Trim()}");
        }

        return true;
    }
}
