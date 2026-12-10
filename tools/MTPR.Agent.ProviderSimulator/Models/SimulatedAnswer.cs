using System.Text.Json.Serialization;

namespace MTPR.Agent.ProviderSimulator.Models;

/// <summary>
/// What the simulator answers a call with: the text of the model, or a failure. A responder writes it, a recording holds it,
/// and the simulator delivers it in the format of the protocol that the call came through.
/// </summary>
public sealed record SimulatedAnswer
{
    /// <summary>
    /// Gets the text of the model. Its JSON form is the list of its lines. A stream that breaks delivers the first chunks of it.
    /// </summary>
    [JsonConverter(typeof(TextLinesConverter))]
    public string? Text { get; init; }

    /// <summary>
    /// Gets why the text ends.
    /// </summary>
    public AnswerFinish Finish { get; init; }

    /// <summary>
    /// Gets the milliseconds that the simulator waits before it answers, as a provider that is slow does.
    /// </summary>
    public int DelayMilliseconds { get; init; }

    /// <summary>
    /// Gets the failure of the call; <see langword="null"/> for a call that succeeds.
    /// </summary>
    public SimulatedFailure? Failure { get; init; }

    /// <summary>
    /// Creates the answer of a call that succeeds.
    /// </summary>
    /// <param name="text">The text of the model.</param>
    /// <param name="finish">Why the text ends.</param>
    /// <returns>The answer.</returns>
    public static SimulatedAnswer Of(string text, AnswerFinish finish = AnswerFinish.Stop) => new() { Text = text, Finish = finish };

    /// <summary>
    /// Creates the answer of a call that fails.
    /// </summary>
    /// <param name="kind">How the call fails.</param>
    /// <param name="status">The HTTP status of a failure of the kind <see cref="FailureKind.Status"/>.</param>
    /// <param name="retryAfterSeconds">The seconds that the provider asks to wait.</param>
    /// <returns>The answer.</returns>
    public static SimulatedAnswer Failing(FailureKind kind, int? status = null, int? retryAfterSeconds = null) =>
        new() { Failure = new() { Kind = kind, Status = status, RetryAfterSeconds = retryAfterSeconds } };

    /// <summary>
    /// Says why the answer cannot be delivered.
    /// </summary>
    /// <returns>The problem, or <see langword="null"/> for an answer that can be delivered.</returns>
    internal string? Problem()
    {
        if (Text is null && Failure is null)
        {
            return "An answer needs a text or a failure.";
        }

        if (Failure is { Kind: FailureKind.Status } && Failure.Status is not (>= 400 and <= 599))
        {
            return "A failure with a status needs a status from 400 to 599.";
        }

        if (DelayMilliseconds < 0 || Failure?.RetryAfterSeconds < 0 || Failure?.AfterChunks < 0)
        {
            return "A wait and a number of chunks cannot be negative.";
        }

        return null;
    }
}
