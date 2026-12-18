using System.Text.Json;
using System.Text.Json.Serialization;

namespace MTPR.Agent.Providers.OpenAiProtocol.Requests;

/// <summary>
/// A tool that the model may call, as a request offers it.
/// </summary>
internal sealed class ChatCompletionTool
{
    /// <summary>
    /// Gets the kind of the tool, which is always a function.
    /// </summary>
    [JsonPropertyName("type")]
    public string Type { get; } = "function";

    /// <summary>
    /// Gets or sets the function.
    /// </summary>
    [JsonPropertyName("function")]
    public required ChatCompletionFunction Function { get; init; }
}

/// <summary>
/// The function of a tool: its name, what it does, and the JSON schema of its arguments.
/// </summary>
internal sealed class ChatCompletionFunction
{
    /// <summary>
    /// Gets or sets the name of the tool.
    /// </summary>
    [JsonPropertyName("name")]
    public required string Name { get; init; }

    /// <summary>
    /// Gets or sets what the tool does.
    /// </summary>
    [JsonPropertyName("description")]
    public required string Description { get; init; }

    /// <summary>
    /// Gets or sets the JSON schema of the arguments.
    /// </summary>
    [JsonPropertyName("parameters")]
    public required JsonElement Parameters { get; init; }
}
