namespace MTPR.Agent.ProviderSimulator.Models;

/// <summary>
/// Asks the simulator to start a run, which becomes the run that new requests are recorded in.
/// </summary>
public sealed record StartRunRequest
{
    /// <summary>
    /// Gets the name of the run; a name with the time of the start when omitted.
    /// </summary>
    public string? Name { get; init; }

    /// <summary>
    /// Gets the name of the recorded run that supplies the answers; a responder answers when omitted.
    /// </summary>
    public string? Replay { get; init; }

    /// <summary>
    /// Gets a value indicating whether a request that departs from the recording is refused.
    /// </summary>
    public bool Strict { get; init; }
}
