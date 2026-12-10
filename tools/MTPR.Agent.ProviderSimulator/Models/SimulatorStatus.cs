namespace MTPR.Agent.ProviderSimulator.Models;

/// <summary>
/// What a running simulator says about itself.
/// </summary>
public sealed record SimulatorStatus
{
    /// <summary>
    /// Gets the address that the simulator listens on.
    /// </summary>
    public string Address { get; init; } = string.Empty;

    /// <summary>
    /// Gets the path of the database.
    /// </summary>
    public string Database { get; init; } = string.Empty;

    /// <summary>
    /// Gets the name of the run that new requests are recorded in.
    /// </summary>
    public string Run { get; init; } = string.Empty;

    /// <summary>
    /// Gets the number of requests that wait for an answer.
    /// </summary>
    public int Waiting { get; init; }

    /// <summary>
    /// Gets the base address for every provider, by the name of the provider.
    /// </summary>
    public IReadOnlyDictionary<string, string> Providers { get; init; } = new Dictionary<string, string>();
}
