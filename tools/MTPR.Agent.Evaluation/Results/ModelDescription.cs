using System.Text.Json.Serialization;

namespace MTPR.Agent.Evaluation.Results;

/// <summary>
/// Where the answers of a run came from.
/// </summary>
/// <param name="Answers">Who answered: <see cref="Responder"/>, <see cref="Recording"/>, <see cref="Service"/> or, for a run without a model, <see cref="Workflow"/>.</param>
/// <param name="Provider">The provider of the agent that sent the calls; <see cref="None"/> for a workflow.</param>
/// <param name="Model">The model that the calls named; <see cref="None"/> for a workflow.</param>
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
    /// Nothing answered: a workflow of the agent did the routine of the scenario without a model.
    /// </summary>
    public const string Workflow = "workflow";

    /// <summary>
    /// The provider and the model of a run without a model.
    /// </summary>
    public const string None = "none";

    /// <summary>
    /// Gets a value indicating whether the provider simulator stood in for the service. Its tokens are estimates, and it knows no price.
    /// </summary>
    [JsonIgnore]
    public bool Simulated => Answers is Responder or Recording;

    /// <summary>
    /// Gets where the answers of a workflow come from: nowhere, because it calls no model.
    /// </summary>
    public static ModelDescription OfWorkflow { get; } = new(Workflow, None, None);
}
