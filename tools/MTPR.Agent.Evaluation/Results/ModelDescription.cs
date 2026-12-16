using System.Text.Json.Serialization;

namespace MTPR.Agent.Evaluation.Results;

/// <summary>
/// Where the answers of a run came from.
/// </summary>
/// <param name="Answers">Who answered: <see cref="Responder"/>, <see cref="Recording"/> or <see cref="Service"/>.</param>
/// <param name="Provider">The provider of the agent that sent the calls.</param>
/// <param name="Model">The model that the calls named.</param>
internal sealed record ModelDescription(string Answers, string Provider, string Model)
{
    /// <summary>
    /// A responder answered through the provider simulator: an assistant on a real model, a person or a program.
    /// </summary>
    public const string Responder = "responder";

    /// <summary>
    /// A recording answered through the provider simulator.
    /// </summary>
    public const string Recording = "recording";

    /// <summary>
    /// The service of the provider answered.
    /// </summary>
    public const string Service = "service";

    /// <summary>
    /// Gets a value indicating whether the provider simulator stood in for the service. Its tokens are estimates, and it knows no price.
    /// </summary>
    [JsonIgnore]
    public bool Simulated => Answers != Service;
}
