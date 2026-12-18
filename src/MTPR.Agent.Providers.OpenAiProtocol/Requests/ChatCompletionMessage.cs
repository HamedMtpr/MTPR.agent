using System.Text.Json.Serialization;

namespace MTPR.Agent.Providers.OpenAiProtocol.Requests;

/// <summary>
/// A single message in an OpenAI-compatible chat completion call.
/// </summary>
internal sealed class ChatCompletionMessage
{
    /// <summary>
    /// Gets or sets the role name.
    /// </summary>
    [JsonPropertyName("role")]
    public required string Role { get; init; }

    /// <summary>
    /// Gets or sets the message text; <see langword="null"/> for a message of the model that only calls tools.
    /// </summary>
    [JsonPropertyName("content")]
    public required string? Content { get; init; }

    /// <summary>
    /// Gets or sets the calls of tools of a message of the model. Omitted for every other message.
    /// </summary>
    [JsonPropertyName("tool_calls")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<ChatCompletionToolCall>? ToolCalls { get; init; }

    /// <summary>
    /// Gets or sets the call that a message of the role <c>tool</c> answers. Omitted for every other message.
    /// </summary>
    [JsonPropertyName("tool_call_id")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ToolCallId { get; init; }
}
