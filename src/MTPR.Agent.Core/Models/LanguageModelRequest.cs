namespace MTPR.Agent.Core.Models;

/// <summary>
/// Provider-independent request sent to a language model.
/// </summary>
/// <param name="Model">Identifier of the model to use.</param>
/// <param name="Messages">Ordered messages, including system instructions.</param>
/// <param name="Temperature">Optional sampling temperature.</param>
/// <param name="MaxOutputTokens">Optional upper bound on generated tokens.</param>
public sealed record LanguageModelRequest(
    string Model,
    IReadOnlyList<ChatMessage> Messages,
    double? Temperature = null,
    int? MaxOutputTokens = null)
{
    /// <summary>
    /// Gets the tools that the model may call in the native form of its provider. Empty when the agent speaks its text protocol,
    /// whose instructions describe the tools.
    /// </summary>
    public IReadOnlyList<ToolDefinition> Tools { get; init; } = [];

    /// <summary>
    /// Gets what the call is for, as the audit log records it, such as <see cref="ModelCallPurposes.Agent"/>; <see langword="null"/> when nobody said.
    /// </summary>
    public string? Purpose { get; init; }
}
