using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Evaluation.Results;
using MTPR.Agent.Evaluation.Running;

namespace MTPR.Agent.Evaluation.Providers;

/// <summary>
/// The service of a provider answers the runs. This costs what the service charges, and nothing is recorded but what the agent itself records.
/// </summary>
internal sealed class ServiceModelSource : IModelSource
{
    private readonly HttpClient http;
    private readonly ILanguageModel model;

    /// <summary>
    /// Initializes the source.
    /// </summary>
    /// <param name="provider">The name of the provider.</param>
    /// <param name="address">The address of the service.</param>
    /// <param name="key">The key of the service; empty for a service that needs none.</param>
    /// <param name="modelName">The model that the calls name.</param>
    /// <param name="timeout">How long one model call may take.</param>
    /// <exception cref="EvaluationException">No provider has the name.</exception>
    public ServiceModelSource(string provider, Uri address, string key, string modelName, TimeSpan timeout)
    {
        http = new() { BaseAddress = address, Timeout = timeout };

        try
        {
            model = ProviderCatalog.Create(provider, http, key);
        }
        catch
        {
            http.Dispose();

            throw;
        }

        Description = new(ModelDescription.Service, provider, modelName);
    }

    /// <inheritdoc />
    public ModelDescription Description { get; }

    /// <inheritdoc />
    public Task<(ILanguageModel? Model, string? ToolCalls)> BeginAsync(string run, string scenario, CancellationToken cancellationToken) =>
        Task.FromResult<(ILanguageModel? Model, string? ToolCalls)>((model, null));

    /// <inheritdoc />
    public Task EndAsync(string run, RunLayout layout, CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        http.Dispose();

        return ValueTask.CompletedTask;
    }
}
