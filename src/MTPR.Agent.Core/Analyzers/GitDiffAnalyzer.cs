using System.Globalization;
using System.Text.RegularExpressions;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Repositories;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Repositories;

namespace MTPR.Agent.Core.Analyzers;

/// <summary>
/// Analyzes git diffs by parsing the unified diff format.
/// </summary>
public sealed partial class GitDiffAnalyzer(ICommandRunner commandRunner) : IGitDiffAnalyzer
{
    [GeneratedRegex(@"^diff --git a/(.*) b/(.*)$")]
    private static partial Regex DiffHeaderRegex();

    [GeneratedRegex(@"^@@ -(\d+),?(\d*) \+(\d+),?(\d*) @@")]
    private static partial Regex HunkHeaderRegex();

    /// <inheritdoc />
    public async Task<IReadOnlyList<FileDiff>> AnalyzeDiffAsync(
        string root,
        string? baseCommit,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);

        string[] args = baseCommit == null
            ? ["diff", "--no-color", "--unified=3"]
            : ["diff", "--no-color", "--unified=3", baseCommit];

        var result = await commandRunner.RunAsync("git", args, root, cancellationToken);

        if (result.ExitCode != 0)
        {
            throw new InvalidOperationException($"Git diff failed: {result.Output}");
        }

        return parseDiff(result.Output);
    }

    private static List<FileDiff> parseDiff(string diffOutput)
    {
        var files = new List<FileDiff>();
        var lines = diffOutput.Split('\n');
        var i = 0;

        while (i < lines.Length)
        {
            var line = lines[i];

            if (line.StartsWith("diff --git", StringComparison.Ordinal))
            {
                var fileDiff = parseFileDiff(lines, ref i);
                if (fileDiff != null)
                {
                    files.Add(fileDiff);
                }
            }
            else
            {
                i++;
            }
        }

        return files;
    }

    private static FileDiff? parseFileDiff(string[] lines, ref int index)
    {
        var diffLine = lines[index];
        var match = DiffHeaderRegex().Match(diffLine);

        if (!match.Success)
        {
            index++;
            return null;
        }

        var oldPath = match.Groups[1].Value;
        var newPath = match.Groups[2].Value;
        index++;

        var changeType = FileChangeType.Modified;
        string? renamedFrom = null;

        // Parse extended headers
        while (index < lines.Length && !lines[index].StartsWith("@@", StringComparison.Ordinal))
        {
            var headerLine = lines[index];

            if (headerLine.StartsWith("new file", StringComparison.Ordinal))
            {
                changeType = FileChangeType.Added;
            }
            else if (headerLine.StartsWith("deleted file", StringComparison.Ordinal))
            {
                changeType = FileChangeType.Deleted;
            }
            else if (headerLine.StartsWith("rename from", StringComparison.Ordinal))
            {
                changeType = FileChangeType.Renamed;
                renamedFrom = headerLine["rename from ".Length..].Trim();
            }
            else if (headerLine.StartsWith("copy from", StringComparison.Ordinal))
            {
                changeType = FileChangeType.Copied;
            }

            index++;

            if (index >= lines.Length || lines[index].StartsWith("diff --git", StringComparison.Ordinal))
            {
                // No hunks, just metadata change
                return new FileDiff(newPath, changeType, renamedFrom, 0, 0, []);
            }
        }

        // Parse hunks
        var hunks = new List<DiffHunk>();
        var addedLines = 0;
        var deletedLines = 0;

        while (index < lines.Length && lines[index].StartsWith("@@", StringComparison.Ordinal))
        {
            var hunk = parseHunk(lines, ref index, ref addedLines, ref deletedLines);
            if (hunk != null)
            {
                hunks.Add(hunk);
            }
        }

        return new FileDiff(newPath, changeType, renamedFrom, addedLines, deletedLines, hunks);
    }

    private static DiffHunk? parseHunk(string[] lines, ref int index, ref int totalAdded, ref int totalDeleted)
    {
        var hunkHeader = lines[index];
        var match = HunkHeaderRegex().Match(hunkHeader);

        if (!match.Success)
        {
            index++;
            return null;
        }

        var oldStart = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
        var oldCount = match.Groups[2].Value.Length > 0 ? int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture) : 1;
        var newStart = int.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture);
        var newCount = match.Groups[4].Value.Length > 0 ? int.Parse(match.Groups[4].Value, CultureInfo.InvariantCulture) : 1;

        index++;

        var hunkLines = new List<DiffLine>();

        while (index < lines.Length)
        {
            var line = lines[index];

            if (line.StartsWith("@@", StringComparison.Ordinal) ||
                line.StartsWith("diff --git", StringComparison.Ordinal))
            {
                break;
            }

            if (line.StartsWith('+'))
            {
                hunkLines.Add(new DiffLine(DiffLineType.Addition, line[1..]));
                totalAdded++;
            }
            else if (line.StartsWith('-'))
            {
                hunkLines.Add(new DiffLine(DiffLineType.Deletion, line[1..]));
                totalDeleted++;
            }
            else if (line.StartsWith(' '))
            {
                hunkLines.Add(new DiffLine(DiffLineType.Context, line[1..]));
            }
            else if (line.StartsWith('\\'))
            {
                // "\ No newline at end of file" - skip
            }

            index++;
        }

        return new DiffHunk(oldStart, oldCount, newStart, newCount, hunkLines);
    }
}
