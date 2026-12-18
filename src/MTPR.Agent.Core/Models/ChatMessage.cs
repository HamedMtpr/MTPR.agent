namespace MTPR.Agent.Core.Models;

/// <summary>
/// A single message of a conversation.
/// </summary>
/// <param name="Role">Author role of the message.</param>
/// <param name="Content">Text content of the message.</param>
public sealed record ChatMessage(ChatRole Role, string Content)
{
    /// <summary>
    /// Gets the calls of tools that the model made in this message in the native form of its provider; empty for every other message.
    /// </summary>
    public IReadOnlyList<NativeToolCall> ToolCalls { get; init; } = [];

    /// <summary>
    /// Gets the identifier of the call that a message of the role <see cref="ChatRole.Tool"/> answers.
    /// </summary>
    public string? ToolCallId { get; init; }

    /// <summary>
    /// Gets the name of the tool whose call a message of the role <see cref="ChatRole.Tool"/> answers.
    /// </summary>
    public string? ToolName { get; init; }

    /// <summary>
    /// Gets a value indicating whether the call that a message of the role <see cref="ChatRole.Tool"/> answers did not succeed.
    /// </summary>
    public bool IsError { get; init; }
}
