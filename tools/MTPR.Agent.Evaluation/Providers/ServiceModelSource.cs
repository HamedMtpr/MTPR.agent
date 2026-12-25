using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Evaluation.Results;
using MTPR.Agent.Evaluation.Running;

namespace MTPR.Agent.Evaluation.Providers;

/// <summary>
/// The service of a provider answers the runs. This costs what the service charges, so the model calls of every run are written as a recording
/// next to it, as they are when the simulator answers: the run can be replayed as often as it is needed, and what was paid for is not lost.
/// </summary>
internal sealed class ServiceModelSource : IModelSource
{
    private readonly HttpClient http;
    private readonly RecordingLanguageModel model;

    /// <summary>
    /// Initializes the source.
    /// </summary>
    /// <param name="provider">The name of the provider.</param>
    /// <param name="address">The address of the service, which ends with a slash.</param>
    /// <param name="key">The key of the service; empty for a service that needs none.</param>
    /// <param name="modelName">The model that the calls name.</param>
    /// <param name="timeout">How long one model call may take.</param>
    /// <exception cref="EvaluationException">No provider has the name.</exception>
    public ServiceModelSource(string provider, Uri address, string key, string modelName, TimeSpan timeout)
    {
        var profile = ProviderCatalog.ProfileOf(provider);
        RequestReader requests = new(profile, address, new HttpClientHandler());

        http = new(requests) { BaseAddress = address, Timeout = timeout };
        model = new(ProviderCatalog.Create(provider, http, key), profile, requests);
        Description = new(ModelDescription.Service, provider, modelName);
    }

    /// <inheritdoc />
    public ModelDescription Description { get; }

    /// <inheritdoc />
    public Task<(ILanguageModel? Model, string? ToolCalls)> BeginAsync(string run, string scenario, CancellationToken cancellationToken)
    {
        model.Restart();

        return Task.FromResult<(ILanguageModel? Model, string? ToolCalls)>((model, null));
    }

    /// <inheritdoc />
    public Task EndAsync(string run, RunLayout layout, CancellationToken cancellationToken)
    {
        model.ToRecording(run).Save(layout.RecordingFile);

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        http.Dispose();

        return ValueTask.CompletedTask;
    }
}
