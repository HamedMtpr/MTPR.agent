using MTPR.Agent.ProviderSimulator.Models;
using MTPR.Agent.ProviderSimulator.Store;

namespace MTPR.Agent.ProviderSimulator.Hosting;

/// <summary>
/// Supplies the answers of a recorded run in their order, and tells a request that is not the recorded one.
/// </summary>
/// <param name="recording">The name of the recorded run.</param>
/// <param name="recorded">The exchanges of the recorded run in their order.</param>
/// <param name="strict">Whether a request that departs from the recording is refused instead of answered.</param>
/// <param name="conversationOf">Reads the whole conversation of an exchange, to say where two requests differ.</param>
internal sealed class ReplayCursor(
    string recording,
    IReadOnlyList<Exchange> recorded,
    bool strict,
    Func<Exchange, IReadOnlyList<ConversationMessage>> conversationOf)
{
    private const int refusedRequest = 400;

    private int position;

    /// <summary>
    /// Takes the next exchange of the recording for a request of the run.
    /// </summary>
    /// <param name="request">The request as it was stored.</param>
    /// <returns>The answer, and how the request departs from the recording when it does.</returns>
    public (SimulatedAnswer Answer, string? Departure) Next(Exchange request)
    {
        var number = ++position;

        if (number > recorded.Count)
        {
            var missing = $"The recording '{recording}' holds {recorded.Count} exchange(s), and this is request {number} of the run.";

            return (refusal(missing), missing);
        }

        var expected = recorded[number - 1];

        // An exchange without a request is an answer of a script, which fits every request.
        if (expected.MessageCount == 0 || expected.ConversationHash == request.ConversationHash)
        {
            return (expected.Answer!, null);
        }

        var departure = $"The request is not request {number} of the recording '{recording}': {differenceOf(conversationOf(expected), conversationOf(request))}";

        return (strict ? refusal(departure) : expected.Answer!, departure);
    }

    private static string differenceOf(IReadOnlyList<ConversationMessage> expected, IReadOnlyList<ConversationMessage> actual)
    {
        var common = Math.Min(expected.Count, actual.Count);
        var different = Enumerable.Range(0, common).FirstOrDefault(index => !ConversationHash.Same(expected[index], actual[index]), common);

        return different < common
            ? $"message {different + 1} with the role '{actual[different].Role}' differs."
            : $"it has {actual.Count} message(s), and the recorded request has {expected.Count}.";
    }

    // A status that the agent does not try again, so that a run that left its recording stops at once.
    private static SimulatedAnswer refusal(string message) =>
        new() { Failure = new() { Kind = FailureKind.Status, Status = refusedRequest, Message = message } };
}
