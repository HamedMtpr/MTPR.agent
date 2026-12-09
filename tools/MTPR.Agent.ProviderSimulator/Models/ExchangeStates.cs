namespace MTPR.Agent.ProviderSimulator.Models;

/// <summary>
/// The states of an exchange in the store.
/// </summary>
public static class ExchangeStates
{
    /// <summary>
    /// The call waits for the answer of a responder.
    /// </summary>
    public const string Waiting = "waiting";

    /// <summary>
    /// The call has its answer: the text of the model, or a failure that was asked for.
    /// </summary>
    public const string Answered = "answered";

    /// <summary>
    /// No responder answered in time, and the simulator answered that itself.
    /// </summary>
    public const string Expired = "expired";

    /// <summary>
    /// The caller went away, or the simulator stopped, before there was an answer.
    /// </summary>
    public const string Abandoned = "abandoned";
}
