namespace MTPR.Agent.Core.Models.Agents;

/// <summary>
/// Tool calls extracted from a language model response.
/// </summary>
/// <param name="Text">Response text with all tool call blocks removed.</param>
/// <param name="Calls">Well-formed tool calls, in the order they appeared.</param>
/// <param name="Errors">Descriptions of the tool call blocks that could not be used.</param>
public sealed record ToolCallParseResult(
    string Text,
    IReadOnlyList<ToolCall> Calls,
    IReadOnlyList<string> Errors)
{
    /// <summary>
    /// Gets a value indicating whether the response contains no tool call blocks at all,
    /// which means the language model considers the task complete.
    /// </summary>
    public bool IsFinalAnswer => Calls.Count == 0 && Errors.Count == 0;
}
