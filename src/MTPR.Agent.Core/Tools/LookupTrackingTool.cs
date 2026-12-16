using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Builders;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Coding;

namespace MTPR.Agent.Core.Tools;

/// <summary>
/// Wraps a tool that searches the documentation, and keeps every search with what it returned for the reviewer of the task.
/// The independent reviewer reads the task and the changes, not the conversation of the author. A task that refers to documentation
/// outside of the changes can only be judged by a reviewer who is given what the author found there.
/// </summary>
/// <param name="inner">The tool that searches.</param>
/// <param name="session">Receives the searches that succeeded.</param>
public sealed class LookupTrackingTool(ITool inner, CodingSession session) : ITool
{
    private const int maxArgumentCharacters = 300;

    // A search returns a handful of sections, each within a limit of its own. The limit here keeps one unusual result from filling the review.
    private const int maxResultCharacters = 4_000;

    /// <inheritdoc />
    public ToolDefinition Definition => inner.Definition;

    /// <inheritdoc />
    public async Task<ToolResult> ExecuteAsync(ToolCall call, CancellationToken cancellationToken)
    {
        var result = await inner.ExecuteAsync(call, cancellationToken);

        // A search that found nothing is kept as well: it says that the author looked. The text is kept with line feeds,
        // so that the reviewer reads the same on every system.
        if (result.Status == ToolStatus.Succeeded)
        {
            session.RecordLookup(new(
                inner.Definition.Name,
                ContextText.Shorten(ContextText.SingleLine(call.Arguments.GetRawText()), maxArgumentCharacters),
                ContextText.Shorten(result.Content.ReplaceLineEndings("\n"), maxResultCharacters)));
        }

        return result;
    }
}
