using MTPR.Agent.ProviderSimulator.Models;

namespace MTPR.Agent.ProviderSimulator.Protocols;

/// <summary>
/// The request of a provider after its protocol checked it, reduced to what every protocol has in common.
/// </summary>
/// <param name="Model">The model that the request names.</param>
/// <param name="Messages">The conversation, with the instructions as its first message when the request has any.</param>
/// <param name="Streamed">Whether the answer is asked for as a stream.</param>
/// <param name="MaxOutputTokens">The limit that the request sets for the tokens of the answer.</param>
/// <param name="Parameters">The body of the request as JSON, without the conversation.</param>
/// <param name="StreamedAsEvents">Whether a stream is asked for as server-sent events. Only the generate-content protocol knows another form.</param>
/// <param name="UsageInStream">Whether the request asks for the usage at the end of a stream. Only the chat completions protocol has to be asked.</param>
internal sealed record ProviderCall(
    string Model,
    IReadOnlyList<ConversationMessage> Messages,
    bool Streamed,
    int? MaxOutputTokens,
    string Parameters,
    bool StreamedAsEvents = true,
    bool UsageInStream = false);
