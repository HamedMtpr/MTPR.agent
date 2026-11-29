using MTPR.Agent.Core.Abstractions.Agents;
using System.Globalization;
using System.Text;
using MTPR.Agent.Core.Models;

namespace MTPR.Agent.Core.Formatters;

/// <summary>
/// Formats tool results as <c>tool_result</c> elements and malformed calls as <c>tool_error</c> elements.
/// </summary>
public sealed class ToolResultFormatter : IToolResultFormatter
{
    /// <inheritdoc />
    public string Format(IReadOnlyList<ToolResult> results, IReadOnlyList<string> errors)
    {
        ArgumentNullException.ThrowIfNull(results);
        ArgumentNullException.ThrowIfNull(errors);

        var builder = new StringBuilder();

        foreach (var result in results)
        {
            builder
                .AppendLine(CultureInfo.InvariantCulture, $"<tool_result id=\"{result.CallId}\" status=\"{result.Status}\">")
                .AppendLine(result.Content)
                .AppendLine("</tool_result>");
        }

        foreach (var error in errors)
        {
            builder.AppendLine(CultureInfo.InvariantCulture, $"<tool_error>{error}</tool_error>");
        }

        return builder.ToString().TrimEnd();
    }
}
