using System.Text.Json.Serialization;

namespace MTPR.Agent.Providers.Google.Responses;

/// <summary>
/// Token usage reported by Gemini. The tokens of the thoughts of the model are counted apart from the tokens of the candidates.
/// </summary>
internal sealed class GeminiUsage
{
    /// <summary>
    /// Gets or sets the prompt token count.
    /// </summary>
    [JsonPropertyName("promptTokenCount")]
    public int PromptTokenCount { get; init; }

    /// <summary>
    /// Gets or sets the generated token count.
    /// </summary>
    [JsonPropertyName("candidatesTokenCount")]
    public int CandidatesTokenCount { get; init; }

    /// <summary>
    /// Gets or sets the prompt tokens that were read from the cache, when the service reports them.
    /// </summary>
    [JsonPropertyName("cachedContentTokenCount")]
    public int? CachedContentTokenCount { get; init; }

    /// <summary>
    /// Gets or sets the tokens of the thoughts of the model, when the service reports them.
    /// </summary>
    [JsonPropertyName("thoughtsTokenCount")]
    public int? ThoughtsTokenCount { get; init; }
}
