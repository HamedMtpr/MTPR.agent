using System.Text;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Coding;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Coding;

namespace MTPR.Agent.Core.Tools;

/// <summary>
/// Reviews the code changes to identify quality issues, coverage gaps, and potential problems.
/// </summary>
public sealed class ReviewCodeTool(
    CodingSession session,
    ICodeReviewer reviewer,
    string workspaceRoot) : ITool
{
    /// <inheritdoc />
    public ToolDefinition Definition { get; } = new(
        "review_code",
        "Reviews the changes made during the task to identify quality issues, test coverage gaps, potential regressions, and architectural violations. Call it before completing the task.",
        ToolJson.Schema(
            """
            {
              "type": "object",
              "properties": {},
              "additionalProperties": false
            }
            """));

    /// <inheritdoc />
    public async Task<ToolResult> ExecuteAsync(ToolCall call, CancellationToken cancellationToken)
    {
        var report = await reviewer.ReviewAsync(session, workspaceRoot, cancellationToken);

        session.SetReview(report);

        var output = formatReport(report);

        return new ToolResult(call.Id, ToolStatus.Succeeded, output);
    }

    private static string formatReport(ReviewReport report)
    {
        var builder = new StringBuilder();
        builder.AppendLine("Code Review Report:");
        builder.AppendLine();
        builder.AppendLine(report.Summary);

        if (report.IncompleteReasons is { Count: > 0 })
        {
            builder.AppendLine();
            builder.AppendLine("Review incomplete:");
            foreach (var reason in report.IncompleteReasons)
            {
                builder.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"  {reason}");
            }
        }

        if (report.Issues.Count == 0)
        {
            return builder.ToString();
        }

        builder.AppendLine();
        builder.AppendLine("Issues:");

        foreach (var group in report.Issues.GroupBy(i => i.Severity).OrderByDescending(g => g.Key))
        {
            builder.AppendLine();
            builder.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"{group.Key}:");

            foreach (var issue in group)
            {
                builder.Append(System.Globalization.CultureInfo.InvariantCulture, $"  [{issue.Category}] {issue.Description}");
                if (issue.Location.Length > 0)
                {
                    builder.Append(System.Globalization.CultureInfo.InvariantCulture, $" ({issue.Location})");
                }
                builder.AppendLine();
            }
        }

        return builder.ToString();
    }
}
