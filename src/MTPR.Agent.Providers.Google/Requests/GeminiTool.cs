using System.Text.Json;
using System.Text.Json.Serialization;

namespace MTPR.Agent.Providers.Google.Requests;

/// <summary>
/// The tools of a Gemini call: the functions that the model may call.
/// </summary>
internal sealed class GeminiTool
{
    /// <summary>
    /// Gets or sets the functions.
    /// </summary>
    [JsonPropertyName("functionDeclarations")]
    public required IReadOnlyList<GeminiFunctionDeclaration> FunctionDeclarations { get; init; }
}

/// <summary>
/// A function that the model may call: its name, what it does, and the JSON schema of its arguments.
/// </summary>
internal sealed class GeminiFunctionDeclaration
{
    /// <summary>
    /// Gets or sets the name of the function.
    /// </summary>
    [JsonPropertyName("name")]
    public required string Name { get; init; }

    /// <summary>
    /// Gets or sets what the function does.
    /// </summary>
    [JsonPropertyName("description")]
    public required string Description { get; init; }

    /// <summary>
    /// Gets or sets the JSON schema of the arguments. The field takes a JSON schema as it is, unlike <c>parameters</c>,
    /// which takes a part of OpenAPI without <c>additionalProperties</c>.
    /// </summary>
    [JsonPropertyName("parametersJsonSchema")]
    public required JsonElement ParametersJsonSchema { get; init; }
}
