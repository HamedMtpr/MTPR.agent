using System.Globalization;
using System.Text;
using System.Xml;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Engineering;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Paths;

namespace MTPR.Agent.Core.Tools;

/// <summary>
/// Lists the code that the last run of every test did not execute, so that the agent knows where tests are missing.
/// </summary>
/// <param name="session">Holds the coverage of the last test run.</param>
/// <param name="pathPolicy">Confines the listed location to the workspace.</param>
/// <param name="workspaceRoot">The absolute workspace root.</param>
public sealed class FindUntestedCodeTool(CodingSession session, IPathPolicy pathPolicy, string workspaceRoot) : ITool
{
    private const int maxFiles = 30;
    private const int maxRanges = 12;
    private const string workspaceScope = ".";

    /// <inheritdoc />
    public ToolDefinition Definition { get; } = new(
        "find_untested_code",
        "Lists the production code that the last run of every test did not execute, the least tested files first:"
        + " 'path: N of M lines not executed', the line ranges, and the lines with a condition of which not every outcome was taken."
        + " The optional path limits the list to a file or a directory. It needs a passing run_tests without a filter since the last change.",
        ToolJson.Schema(
            """
            {
              "type": "object",
              "properties": {
                "path": { "type": "string" }
              },
              "additionalProperties": false
            }
            """));

    /// <inheritdoc />
    public Task<ToolResult> ExecuteAsync(ToolCall call, CancellationToken cancellationToken)
    {
        var scope = RepositoryPath.ToRelative(workspaceRoot, pathPolicy.Resolve(ToolJson.GetOptionalString(call.Arguments, "path", workspaceScope)));

        var coverage = session.TestCoverage;

        if (coverage is null || coverage.Reports.Count == 0)
        {
            return Task.FromResult(new ToolResult(
                call.Id,
                ToolStatus.Failed,
                "No coverage of the current code is known. Run every test with run_tests, without a filter, after the last change:"
                + " the coverage is collected from a run in which the tests pass."));
        }

        try
        {
            var gaps = CoverageGapFinder
                .Find(coverage.Reports, workspaceRoot)
                .Where(gap => !RepositoryPath.IsTestPath(gap.Path) && RepositoryPath.IsAtOrBelow(gap.Path, scope))
                .ToList();

            return Task.FromResult(new ToolResult(call.Id, ToolStatus.Succeeded, format(gaps)));
        }
        catch (XmlException exception)
        {
            return Task.FromResult(new ToolResult(call.Id, ToolStatus.Failed, $"A coverage report of the last test run cannot be read: {exception.Message}"));
        }
    }

    private static string format(List<CoverageGap> gaps)
    {
        if (gaps.Count == 0)
        {
            return "The last test run executed every line and every condition of the code that it measured here.";
        }

        var builder = new StringBuilder();

        foreach (var gap in gaps.Take(maxFiles))
        {
            builder.AppendLine(CultureInfo.InvariantCulture, $"{gap.Path}: {gap.UncoveredLines} of {gap.CoverableLines} lines not executed");

            if (gap.UncoveredRanges.Count > 0)
            {
                builder.AppendLine(CultureInfo.InvariantCulture, $"    not executed: {join(gap.UncoveredRanges)}");
            }

            if (gap.PartlyCoveredLines.Count > 0)
            {
                builder.AppendLine(
                    CultureInfo.InvariantCulture,
                    $"    conditions partly taken: {join([.. gap.PartlyCoveredLines.Select(line => line.ToString(CultureInfo.InvariantCulture))])}");
            }
        }

        if (gaps.Count > maxFiles)
        {
            builder.AppendLine(CultureInfo.InvariantCulture, $"({gaps.Count - maxFiles} more files; narrow the path.)");
        }

        return builder.ToString().TrimEnd();
    }

    private static string join(IReadOnlyList<string> items) =>
        items.Count <= maxRanges
            ? string.Join(", ", items)
            : $"{string.Join(", ", items.Take(maxRanges))} and {items.Count - maxRanges} more";
}
