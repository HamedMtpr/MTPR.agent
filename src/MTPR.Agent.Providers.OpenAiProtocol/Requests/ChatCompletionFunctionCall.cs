using System.Text.Json.Serialization;

namespace MTPR.Agent.Providers.OpenAiProtocol.Requests;

/// <summary>
/// The function of a call of a tool: its name, and its arguments as the text of a JSON object.
/// </summary>
internal sealed class ChatCompletionFunctionCall
{
    /// <summary>
    /// Gets or sets the name of the tool.
    /// </summary>
    [JsonPropertyName("name")]
    public string? Name { get; init; }

    /// <summary>
    /// Gets or sets the arguments as the model wrote them.
    /// </summary>
    [JsonPropertyName("arguments")]
    public string? Arguments { get; init; }
}
