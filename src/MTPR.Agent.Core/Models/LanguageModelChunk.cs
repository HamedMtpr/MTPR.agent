namespace MTPR.Agent.Core.Models;

/// <summary>
/// Incremental part of a streamed completion.
/// </summary>
/// <param name="ContentDelta">Text generated since the previous chunk.</param>
/// <param name="FinishReason">Why the model stopped, set only on the last chunk.</param>
public sealed record LanguageModelChunk(
    string ContentDelta,
    FinishReason? FinishReason = null)
{
    /// <summary>
    /// Gets the parts of the calls of tools that the chunk carries; empty for a chunk without them.
    /// <see cref="ToolCallDelta.Assemble"/> puts the parts of a stream together.
    /// </summary>
    public IReadOnlyList<ToolCallDelta> ToolCalls { get; init; } = [];
}
