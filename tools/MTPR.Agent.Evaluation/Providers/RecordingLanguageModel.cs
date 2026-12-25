using System.Text.Json;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.ProviderSimulator;
using MTPR.Agent.ProviderSimulator.Models;
using MTPR.Agent.ProviderSimulator.Protocols;
using MTPR.Agent.ProviderSimulator.Recordings;
using MTPR.Agent.ProviderSimulator.Store;

namespace MTPR.Agent.Evaluation.Providers;

/// <summary>
/// Records the calls of a run against the service of a provider in the form in which the provider simulator records its runs: every request
/// as what it adds to an earlier one, and what the service answered. The recording replays the run without the service and what it charges.
/// A failed call is recorded as well, because the agent tries it again and the run goes on behind it.
/// The agent makes the calls of a run one after the other, and one run is recorded at a time.
/// </summary>
/// <param name="inner">The provider that calls the service.</param>
/// <param name="profile">The provider as the simulator knows it.</param>
/// <param name="requests">Reads the requests that the provider sends.</param>
internal sealed class RecordingLanguageModel(ILanguageModel inner, ProviderProfile profile, RequestReader requests) : ILanguageModel
{
    private readonly List<RecordedExchange> exchanges = [];

    // How many messages the conversation of every recorded request has, and its hash, by which a later request is found to continue it.
    private readonly List<(int Count, string Hash)> conversations = [];

    /// <summary>
    /// Forgets what was recorded, so that the calls of the next run are recorded from the first one on.
    /// </summary>
    public void Restart()
    {
        exchanges.Clear();
        conversations.Clear();
    }

    /// <summary>
    /// Writes the calls that were recorded as a recording.
    /// </summary>
    /// <param name="run">The name of the run.</param>
    /// <returns>The recording.</returns>
    public Recording ToRecording(string run) => new() { Run = run, Exchanges = [.. exchanges] };

    /// <inheritdoc />
    public async Task<LanguageModelResponse> CompleteAsync(LanguageModelRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        LanguageModelResponse response;

        try
        {
            response = await inner.CompleteAsync(request, cancellationToken);
        }
        catch (Exception exception)
        {
            record(request.Model, failureOf(exception));

            throw;
        }

        record(request.Model, answerOf(response));

        return response;
    }

    /// <inheritdoc />
    /// <remarks>The agent asks for complete answers only. A stream is passed on, and it is not recorded.</remarks>
    public IAsyncEnumerable<LanguageModelChunk> StreamAsync(LanguageModelRequest request, CancellationToken cancellationToken) =>
        inner.StreamAsync(request, cancellationToken);

    // A request extends the earlier request whose whole conversation is the beginning of its own, the longest of them and of these the latest,
    // as in the store of the simulator. A request that was sent again extends itself by nothing.
    private void record(string model, SimulatedAnswer answer)
    {
        var call = requests.Take();
        var messages = call?.Messages ?? [];
        var hashes = ConversationHash.Prefixes(messages);
        var (position, count) = conversations
            .Select((conversation, index) => (Position: index + 1, conversation.Count, conversation.Hash))
            .Where(earlier => earlier.Count > 0 && earlier.Count <= hashes.Count && hashes[earlier.Count - 1] == earlier.Hash)
            .Select(earlier => (earlier.Position, earlier.Count))
            .OrderByDescending(earlier => earlier.Count)
            .ThenByDescending(earlier => earlier.Position)
            .FirstOrDefault();

        conversations.Add((hashes.Count, hashes.LastOrDefault(string.Empty)));
        exchanges.Add(new()
        {
            Provider = profile.Name,
            Model = model,
            OfferedTools = call?.Tools.Count > 0,
            Extends = position == 0 ? null : position,
            Added = [.. messages.Skip(count)],
            Answer = answer,
        });
    }

    // The calls of the protocol are kept as the simulator reads them back: as blocks behind the text, with the identifiers of the service.
    private static SimulatedAnswer answerOf(LanguageModelResponse response) =>
        SimulatedAnswer.Of(
            NativeCalls.WithBlocks(response.Content, [.. response.ToolCalls.Select(call => NativeCalls.Block(call.Id, call.Name, call.Arguments))]),
            response.FinishReason switch
            {
                FinishReason.Length => AnswerFinish.Length,
                FinishReason.ContentFilter => AnswerFinish.Filter,
                _ => AnswerFinish.Stop,
            });

    // A provider that has no answer to give out says so with a failure that has neither a status nor a cause: the service sent something else.
    private static SimulatedAnswer failureOf(Exception exception) =>
        exception switch
        {
            LanguageModelException { StatusCode: { } status and >= 400 and <= 599 } failed =>
                SimulatedAnswer.Failing(FailureKind.Status, status, failed.RetryAfter is { } wait ? (int)Math.Ceiling(wait.TotalSeconds) : null),
            JsonException or LanguageModelException { StatusCode: null, InnerException: null } => SimulatedAnswer.Failing(FailureKind.Unreadable),
            _ => SimulatedAnswer.Failing(FailureKind.Disconnect),
        };
}
