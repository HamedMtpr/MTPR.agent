using System.Text.Json.Serialization;

namespace MTPR.Agent.Providers.OpenAiProtocol.Requests;

/// <summary>
/// A call of a tool that the model made, as a message of the model carries it back to the service.
/// </summary>
internal sealed class ChatCompletionToolCall
{
    /// <summary>
    /// Gets or sets the identifier that the service gave the call.
    /// </summary>
    [JsonPropertyName("id")]
    public required string Id { get; init; }

    /// <summary>
    /// Gets the kind of the call, which is always a function.
    /// </summary>
    [JsonPropertyName("type")]
    public string Type { get; } = "function";

    /// <summary>
    /// Gets or sets the called function.
    /// </summary>
    [JsonPropertyName("function")]
    public required ChatCompletionFunctionCall Function { get; init; }
}
