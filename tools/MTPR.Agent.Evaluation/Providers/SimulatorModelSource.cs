using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Evaluation.Results;
using MTPR.Agent.Evaluation.Running;
using MTPR.Agent.ProviderSimulator;
using MTPR.Agent.ProviderSimulator.Recordings;

namespace MTPR.Agent.Evaluation.Providers;

/// <summary>
/// The provider simulator answers the runs, so they need no key and cost nothing. One simulator serves all runs of an evaluation,
/// each in a run of its own, and the model calls of every run are written as a recording next to it.
/// </summary>
internal sealed class SimulatorModelSource : IModelSource
{
    private const string recordingExtension = ".json";

    private readonly SimulatorHost simulator;
    private readonly SimulatorClient client;
    private readonly HttpClient http;
    private readonly ILanguageModel model;
    private readonly string? recordings;

    private SimulatorModelSource(SimulatorHost simulator, HttpClient http, ILanguageModel model, SimulatorSettings settings)
    {
        this.simulator = simulator;
        this.http = http;
        this.model = model;
        client = simulator.CreateClient();
        recordings = settings.Recordings;
        Description = new(recordings is null ? ModelDescription.Responder : ModelDescription.Recording, settings.Provider, settings.Model);
    }

    /// <inheritdoc />
    public ModelDescription Description { get; }

    /// <summary>
    /// Gets the address that the simulator listens on.
    /// </summary>
    public Uri Address => simulator.Address;

    /// <summary>
    /// Starts the simulator.
    /// </summary>
    /// <param name="settings">How the simulator is started.</param>
    /// <param name="output">Shows what the simulator does while a responder answers.</param>
    /// <param name="cancellationToken">Cancels the start.</param>
    /// <returns>The source, which the caller disposes to stop the simulator.</returns>
    /// <exception cref="EvaluationException">No provider has the name.</exception>
    /// <exception cref="SimulatorException">The simulator cannot start.</exception>
    public static async Task<SimulatorModelSource> StartAsync(SimulatorSettings settings, TextWriter output, CancellationToken cancellationToken)
    {
        var profile = ProviderCatalog.ProfileOf(settings.Provider);

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(settings.DatabasePath))!);

        var simulator = await SimulatorHost.StartAsync(
            new()
            {
                Port = settings.Port,
                DatabasePath = settings.DatabasePath,
                AnswerWait = settings.Timeout,

                // A recording answers at once, and the events of the run say what happens. With a responder the requests are worth following.
                Output = settings.Recordings is null ? output : TextWriter.Null,
            },
            cancellationToken);

        // The provider waits a little longer than the simulator, so that a responder who is late is told so by the simulator.
        HttpClient http = new() { BaseAddress = new(simulator.UrlOf(profile)), Timeout = settings.Timeout + TimeSpan.FromSeconds(30) };

        return new(simulator, http, ProviderCatalog.Create(settings.Provider, http, "evaluation-without-a-key"), settings);
    }

    /// <summary>
    /// Names the recording that answers the runs of a scenario.
    /// </summary>
    /// <param name="recordings">A recording, which answers every scenario, or a directory that holds one with the name of each scenario.</param>
    /// <param name="scenario">The name of the scenario.</param>
    /// <returns>The path of the recording, which need not exist.</returns>
    public static string RecordingOf(string recordings, string scenario) =>
        File.Exists(recordings) ? recordings : Path.Combine(recordings, scenario + recordingExtension);

    /// <inheritdoc />
    /// <remarks>
    /// A recording keeps the form in which its run called the tools: the results of native calls are messages of their own. Its run replays
    /// in that form, whatever the settings choose, so that the requests of the replay are the recorded ones. A script holds answers only,
    /// which fit either form, and its run takes the form of the settings.
    /// </remarks>
    public async Task<(ILanguageModel? Model, string? ToolCalls)> BeginAsync(string run, string scenario, CancellationToken cancellationToken)
    {
        if (recordings is null)
        {
            await client.StartRunAsync(run, cancellationToken: cancellationToken);

            return (model, null);
        }

        var file = RecordingOf(recordings, scenario);

        if (!File.Exists(file))
        {
            throw new EvaluationException($"The recording '{file}' for the scenario '{scenario}' does not exist.");
        }

        var recording = Recording.Load(file);

        // The answers are replayed in their order whatever the requests are: the output of a build differs from machine to machine.
        var recorded = await client.ImportAsync(recording, $"{run}.recorded", cancellationToken);

        await client.StartRunAsync(run, recorded.Name, strict: false, cancellationToken);

        return (model, recording.ToolCalls);
    }

    /// <inheritdoc />
    public async Task EndAsync(string run, RunLayout layout, CancellationToken cancellationToken) =>
        (await client.ExportAsync(run, cancellationToken)).Save(layout.RecordingFile);

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        client.Dispose();
        http.Dispose();
        await simulator.DisposeAsync();
    }
}
