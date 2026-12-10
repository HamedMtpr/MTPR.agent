namespace MTPR.Agent.ProviderSimulator.Models;

/// <summary>
/// Where the answer of an exchange and the exchanges of a run come from.
/// </summary>
public static class AnswerSources
{
    /// <summary>
    /// A responder wrote the answer: an assistant on a real model, a person or a program.
    /// </summary>
    public const string Responder = "responder";

    /// <summary>
    /// A recorded run supplied the answer.
    /// </summary>
    public const string Replay = "replay";

    /// <summary>
    /// The exchange was read from the file of a recording.
    /// </summary>
    public const string Recording = "recording";

    /// <summary>
    /// The simulator answered by itself: for a request that is too long, for a wait that ran out, and for a caller that went away.
    /// </summary>
    public const string Simulator = "simulator";
}
