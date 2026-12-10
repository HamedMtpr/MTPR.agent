using System.Text.Json.Serialization;

namespace MTPR.Agent.ProviderSimulator.Models;

/// <summary>
/// A run of the store: the exchanges of one task of the agent, or of one recording that was read from a file.
/// </summary>
public sealed record SimulatorRun
{
    /// <summary>
    /// Gets the name of the run.
    /// </summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>
    /// Gets where the answers of the run come from, one of <see cref="AnswerSources"/>.
    /// </summary>
    public string Source { get; init; } = string.Empty;

    /// <summary>
    /// Gets the name of the recorded run that this run replays.
    /// </summary>
    public string? Replays { get; init; }

    /// <summary>
    /// Gets a value indicating whether a request that departs from the recording is refused.
    /// </summary>
    public bool Strict { get; init; }

    /// <summary>
    /// Gets when the run was started.
    /// </summary>
    public DateTimeOffset CreatedAt { get; init; }

    /// <summary>
    /// Gets the number of exchanges of the run.
    /// </summary>
    public int Exchanges { get; init; }

    /// <summary>
    /// Gets the number of requests of the run that wait for an answer.
    /// </summary>
    public int Waiting { get; init; }

    /// <summary>
    /// Gets the number of requests of the run that depart from the recording that it replays.
    /// </summary>
    public int Departures { get; init; }

    /// <summary>
    /// Gets a value indicating whether new requests are recorded in this run.
    /// </summary>
    public bool Current { get; init; }

    /// <summary>
    /// Gets the key of the run in the store.
    /// </summary>
    [JsonIgnore]
    internal long Id { get; init; }
}
