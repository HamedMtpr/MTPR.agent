using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Evaluation.Results;
using MTPR.Agent.Evaluation.Running;

namespace MTPR.Agent.Evaluation.Providers;

/// <summary>
/// The source of the runs of workflows: there is none. A workflow calls no model, so neither a provider, nor the provider simulator,
/// nor a key takes part in its runs.
/// </summary>
internal sealed class WorkflowSource : IModelSource
{
    /// <inheritdoc />
    public ModelDescription Description => ModelDescription.OfWorkflow;

    /// <inheritdoc />
    public Task<(ILanguageModel? Model, string? ToolCalls)> BeginAsync(string run, string scenario, CancellationToken cancellationToken) =>
        Task.FromResult<(ILanguageModel? Model, string? ToolCalls)>((null, null));

    /// <inheritdoc />
    public Task EndAsync(string run, RunLayout layout, CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc />
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
