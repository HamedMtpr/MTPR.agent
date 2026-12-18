using MTPR.Agent.Core.Models;

namespace MTPR.Agent.Core.Monitoring;

/// <summary>
/// Estimates the tokens of a model call from the length of its text, for a provider that reports no usage.
/// The estimate keeps the limits working; it is not what the provider charges. In the native form of the tool calls,
/// the definitions of the tools and the calls in the conversation are text that the request carries as well.
/// </summary>
internal static class UsageEstimator
{
    private const int charactersPerToken = 4;

    public static TokenUsage Estimate(LanguageModelRequest request, int completionCharacters) =>
        new(tokensOf(request.Messages.Sum(charactersOf) + request.Tools.Sum(charactersOf)), tokensOf(completionCharacters));

    /// <returns>The characters of the text and of the calls of tools of a response.</returns>
    public static int CharactersOf(LanguageModelResponse response) => response.Content.Length + response.ToolCalls.Sum(charactersOf);

    /// <returns>The characters of the text and of the parts of calls of tools of a chunk of a stream.</returns>
    public static int CharactersOf(LanguageModelChunk chunk) =>
        chunk.ContentDelta.Length + chunk.ToolCalls.Sum(delta => (delta.Name?.Length ?? 0) + delta.Arguments.Length);

    private static int charactersOf(ChatMessage message) => message.Content.Length + message.ToolCalls.Sum(charactersOf);

    private static int charactersOf(NativeToolCall call) => call.Name.Length + call.Arguments.Length;

    private static int charactersOf(ToolDefinition tool) => tool.Name.Length + tool.Description.Length + tool.ParametersSchema.GetRawText().Length;

    private static int tokensOf(int characters) => (characters + charactersPerToken - 1) / charactersPerToken;
}
