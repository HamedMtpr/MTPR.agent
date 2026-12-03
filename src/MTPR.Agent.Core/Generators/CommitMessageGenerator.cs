using System.Globalization;
using System.Text.RegularExpressions;
using MTPR.Agent.Core.Abstractions;

namespace MTPR.Agent.Core.Generators;

/// <summary>
/// Generates conventional commit messages from git diff output.
/// </summary>
public sealed partial class CommitMessageGenerator(ICommandRunner commandRunner, string workspaceRoot)
{
    /// <summary>
    /// Generates a commit message suggestion based on the current changes.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A suggested commit message in the format type(scope): summary.</returns>
    public async Task<string> GenerateAsync(CancellationToken cancellationToken)
    {
        var diffResult = await commandRunner
            .RunAsync("git", ["diff", "--cached", "--stat"], workspaceRoot, cancellationToken);

        if (diffResult.ExitCode != 0)
        {
            throw new InvalidOperationException($"Cannot inspect staged changes: {diffResult.Output}");
        }

        if (string.IsNullOrWhiteSpace(diffResult.Output))
        {
            var statusResult = await commandRunner
                .RunAsync("git", ["diff", "--stat"], workspaceRoot, cancellationToken);

            if (statusResult.ExitCode != 0)
            {
                throw new InvalidOperationException($"Cannot inspect unstaged changes: {statusResult.Output}");
            }

            if (string.IsNullOrWhiteSpace(statusResult.Output))
            {
                return "chore(repo): update files";
            }

            return analyzeChanges(statusResult.Output);
        }

        return analyzeChanges(diffResult.Output);
    }

    private static string analyzeChanges(string diffStat)
    {
        var lines = diffStat.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        var changedFiles = new List<string>();
        var insertions = 0;
        var deletions = 0;

        foreach (var line in lines)
        {
            var match = filePattern().Match(line);
            if (match.Success)
            {
                changedFiles.Add(match.Groups[1].Value.Trim());
            }

            var summaryMatch = summaryPattern().Match(line);
            if (summaryMatch.Success)
            {
                if (summaryMatch.Groups[1].Success)
                {
                    insertions = int.Parse(summaryMatch.Groups[1].Value, CultureInfo.InvariantCulture);
                }

                if (summaryMatch.Groups[2].Success)
                {
                    deletions = int.Parse(summaryMatch.Groups[2].Value, CultureInfo.InvariantCulture);
                }
            }
        }

        if (changedFiles.Count == 0)
        {
            return "chore(repo): update files";
        }

        var (type, scope) = inferTypeAndScope(changedFiles, insertions, deletions);
        var summary = inferSummary(changedFiles, insertions, deletions);

        return $"{type}({scope}): {summary}";
    }

    private static (string type, string scope) inferTypeAndScope(List<string> files, int insertions, int deletions)
    {
        var testFiles = files.Count(f => f.Contains("/Tests/", StringComparison.Ordinal) || f.EndsWith("Tests.cs", StringComparison.Ordinal));
        var docFiles = files.Count(f => f.StartsWith("docs/", StringComparison.Ordinal) || f.EndsWith(".md", StringComparison.Ordinal));
        var coreFiles = files.Count(f => f.Contains("/MTPR.Agent.Core/", StringComparison.Ordinal));
        var toolFiles = files.Count(f => f.Contains("/Tools/", StringComparison.Ordinal));

        if (testFiles == files.Count)
        {
            return ("test", inferScope(files));
        }

        if (docFiles == files.Count)
        {
            return ("docs", inferScope(files));
        }

        if (deletions > insertions * 2)
        {
            return ("refactor", inferScope(files));
        }

        if (toolFiles > 0)
        {
            return ("feat", "tools");
        }

        if (coreFiles > 0)
        {
            return ("feat", "core");
        }

        return ("chore", inferScope(files));
    }

    private static string inferScope(List<string> files)
    {
        if (files.Count == 1)
        {
            var file = files[0];
            if (file.Contains('/'))
            {
                var parts = file.Split('/');
                return sanitizeScope(parts[^2]);
            }

            return sanitizeScope(Path.GetFileNameWithoutExtension(file));
        }

        var commonPrefix = findCommonPrefix(files);
        if (!string.IsNullOrEmpty(commonPrefix) && commonPrefix.Contains('/'))
        {
            var parts = commonPrefix.TrimEnd('/').Split('/');
            return sanitizeScope(parts[^1]);
        }

        return "repo";
    }

    private static string sanitizeScope(string scope)
    {
        var sanitized = scope
            .ToLowerInvariant()
            .Replace(' ', '-')
            .Replace('_', '-');

        var validScope = scopeSanitizationPattern().Replace(sanitized, string.Empty);
        return string.IsNullOrEmpty(validScope) ? "repo" : validScope;
    }

    private static string inferSummary(List<string> files, int insertions, int deletions)
    {
        if (files.Count == 1)
        {
            var fileName = Path.GetFileNameWithoutExtension(files[0]);
            if (deletions == 0)
            {
                return $"add {fileName}";
            }

            if (insertions == 0)
            {
                return $"remove {fileName}";
            }

            return $"update {fileName}";
        }

        if (deletions > insertions * 2)
        {
            return "refactor code structure";
        }

        if (insertions > deletions * 2)
        {
            return "add new functionality";
        }

        return $"update {files.Count} files";
    }

    private static string findCommonPrefix(List<string> paths)
    {
        var prefix = paths[0];
        foreach (var path in paths.Skip(1))
        {
            var i = 0;
            while (i < prefix.Length && i < path.Length && prefix[i] == path[i])
            {
                i++;
            }

            prefix = prefix[..i];
            if (string.IsNullOrEmpty(prefix))
            {
                break;
            }
        }

        return prefix;
    }

    [GeneratedRegex(@"^\s*(.+?)\s+\|")]
    private static partial Regex filePattern();

    [GeneratedRegex(@"\bfiles? changed(?:, (\d+) insertions?\(\+\))?(?:, (\d+) deletions?\(-\))?")]
    private static partial Regex summaryPattern();

    [GeneratedRegex(@"[^a-z0-9\-]")]
    private static partial Regex scopeSanitizationPattern();
}
