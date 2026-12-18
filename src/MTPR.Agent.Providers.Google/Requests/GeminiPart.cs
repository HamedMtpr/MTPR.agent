using System.Text.Json;
using System.Text.Json.Serialization;

namespace MTPR.Agent.Providers.Google.Requests;

/// <summary>
/// One part of a Gemini content entry: a text, a call of a function that the model made, or the response to such a call.
/// </summary>
internal sealed class GeminiPart
{
    /// <summary>
    /// Gets or sets the text.
    /// </summary>
    [JsonPropertyName("text")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Text { get; init; }

    /// <summary>
    /// Gets or sets the call of a function that the model made.
    /// </summary>
    [JsonPropertyName("functionCall")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public GeminiFunctionCall? FunctionCall { get; init; }

    /// <summary>
    /// Gets or sets the response to a call of a function.
    /// </summary>
    [JsonPropertyName("functionResponse")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public GeminiFunctionResponse? FunctionResponse { get; init; }

    /// <summary>
    /// Gets or sets the signature of the thoughts of the model that a part carries, which the service asks to get back with the part.
    /// </summary>
    [JsonPropertyName("thoughtSignature")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ThoughtSignature { get; init; }
}

/// <summary>
/// A call of a function: its name, its arguments as a JSON object, and the identifier that the service gave it.
/// </summary>
internal sealed class GeminiFunctionCall
{
    /// <summary>
    /// Gets or sets the identifier of the call. Omitted when the service gave none.
    /// </summary>
    [JsonPropertyName("id")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Id { get; init; }

    /// <summary>
    /// Gets or sets the name of the function.
    /// </summary>
    [JsonPropertyName("name")]
    public string? Name { get; init; }

    /// <summary>
    /// Gets or sets the arguments.
    /// </summary>
    [JsonPropertyName("args")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JsonElement? Args { get; init; }
}

/// <summary>
/// The response to a call of a function: the name of the function, the identifier of the call, and what it returned as a JSON object.
/// </summary>
internal sealed class GeminiFunctionResponse
{
    /// <summary>
    /// Gets or sets the identifier of the call. Omitted when the service gave none.
    /// </summary>
    [JsonPropertyName("id")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Id { get; init; }

    /// <summary>
    /// Gets or sets the name of the function.
    /// </summary>
    [JsonPropertyName("name")]
    public required string Name { get; init; }

    /// <summary>
    /// Gets or sets what the call returned: <c>output</c> for a call that succeeded, <c>error</c> for one that did not.
    /// </summary>
    [JsonPropertyName("response")]
    public required IReadOnlyDictionary<string, string> Response { get; init; }
}
