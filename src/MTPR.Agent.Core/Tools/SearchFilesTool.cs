using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Models;

namespace MTPR.Agent.Core.Tools;

/// <summary>
/// Searches the text files under a workspace directory for lines containing a query. Links are not followed.
/// </summary>
/// <param name="pathPolicy">Confines the search to the workspace.</param>
/// <param name="canRead">Decides for every file whether the search may read it; every file is read when omitted.</param>
public sealed class SearchFilesTool(IPathPolicy pathPolicy, Func<string, bool>? canRead = null) : ITool
{
    private const int maxMatches = 100;
    private const long maxFileBytes = 1_000_000;
    private const string gitDirectory = ".git";

    // A link is neither read nor followed: it can lead out of the workspace, and what it names inside the workspace is found at its own place.
    private static readonly EnumerationOptions searchedEntries = new()
    {
        RecurseSubdirectories = true,
        IgnoreInaccessible = true,
        AttributesToSkip = FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint
    };

    /// <inheritdoc />
    public ToolDefinition Definition { get; } = new(
        "search_files",
        "Searches text files for lines containing the query (case-insensitive). Returns 'path:line: text'.",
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

    private IEnumerable<string> enumerateFiles(string root) =>
        Directory.
            EnumerateFiles(root, "*", searchedEntries).
            Where(file => !isInsideGitDirectory(root, file)).
            Where(file => new FileInfo(file).Length <= maxFileBytes).
            Where(file => canRead is null || canRead(file)).
            Order(StringComparer.Ordinal);

    private static bool isInsideGitDirectory(string root, string file) =>
        Path.GetRelativePath(root, file).
            Split(Path.DirectorySeparatorChar).
            Contains(gitDirectory);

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
