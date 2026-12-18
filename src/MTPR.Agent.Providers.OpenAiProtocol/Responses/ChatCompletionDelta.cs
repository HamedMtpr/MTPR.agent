using System.Text.Json.Serialization;
using MTPR.Agent.Providers.OpenAiProtocol.Requests;

namespace MTPR.Agent.Providers.OpenAiProtocol.Responses;

/// <summary>
/// Incremental message content of a streamed choice.
/// </summary>
internal sealed class ChatCompletionDelta
{
    /// <summary>
    /// Gets the text generated since the previous event.
    /// </summary>
    [JsonPropertyName("content")]
    public string? Content { get; init; }

    /// <summary>
    /// Gets the parts of calls of tools that the event carries.
    /// </summary>
    [JsonPropertyName("tool_calls")]
    public List<ChatCompletionToolCallDelta>? ToolCalls { get; init; }
}

/// <summary>
/// A part of a call of a tool in a stream: the first part of a call carries its identifier and its name, the later ones pieces of its arguments.
/// </summary>
internal sealed class ChatCompletionToolCallDelta
{
    /// <summary>
    /// Gets the position of the call in the answer.
    /// </summary>
    [JsonPropertyName("index")]
    public int Index { get; init; }

    /// <summary>
    /// Gets the identifier of the call, when the part carries it.
    /// </summary>
    [JsonPropertyName("id")]
    public string? Id { get; init; }

    /// <summary>
    /// Gets the part of the called function.
    /// </summary>
    [JsonPropertyName("function")]
    public ChatCompletionFunctionCall? Function { get; init; }
}
