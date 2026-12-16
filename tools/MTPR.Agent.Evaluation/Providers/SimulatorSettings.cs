namespace MTPR.Agent.Evaluation.Providers;

/// <summary>
/// How the provider simulator of an evaluation is started.
/// </summary>
/// <param name="Provider">The name of the provider of the agent that calls the simulator.</param>
/// <param name="Model">The model that the calls name.</param>
/// <param name="Port">The port that the simulator listens on; with 0 the system picks a free one.</param>
/// <param name="DatabasePath">The path of the database of the simulator. A responder finds the simulator through it.</param>
/// <param name="Recordings">
/// The recording that answers the runs: a file, or a directory with one file for every scenario, named after the scenario.
/// Without it a responder answers.
/// </param>
/// <param name="Timeout">How long one model call may take: how long a responder has for an answer.</param>
internal sealed record SimulatorSettings(string Provider, string Model, int Port, string DatabasePath, string? Recordings, TimeSpan Timeout);
