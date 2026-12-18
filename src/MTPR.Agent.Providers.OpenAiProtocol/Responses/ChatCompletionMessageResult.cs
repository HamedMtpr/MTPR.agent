using System.Text.Json.Serialization;
using MTPR.Agent.Providers.OpenAiProtocol.Requests;

namespace MTPR.Agent.Providers.OpenAiProtocol.Responses;

/// <summary>
/// Generated message content.
/// </summary>
internal sealed class ChatCompletionMessageResult
{
    /// <summary>
    /// Gets or sets the generated text.
    /// </summary>
    [JsonPropertyName("content")]
    public string? Content { get; init; }

    /// <summary>
    /// Gets or sets the calls of tools that the model made.
    /// </summary>
    [JsonPropertyName("tool_calls")]
    public List<ChatCompletionToolCallResult>? ToolCalls { get; init; }
}

/// <summary>
/// A call of a tool in an answer of the service.
/// </summary>
internal sealed class ChatCompletionToolCallResult
{
    /// <summary>
    /// Gets or sets the identifier that the service gave the call.
    /// </summary>
    [JsonPropertyName("id")]
    public string? Id { get; init; }

    /// <summary>
    /// Gets or sets the called function.
    /// </summary>
    [JsonPropertyName("function")]
    public ChatCompletionFunctionCall? Function { get; init; }
}
