using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Evaluation.Results;
using MTPR.Agent.Evaluation.Running;

namespace MTPR.Agent.Evaluation.Providers;

/// <summary>
/// Where the answers of the runs of one evaluation come from: the provider simulator with a responder or a recording behind it,
/// or the service of a provider. In every case the agent calls a provider of its own over HTTP. A workflow has no source of answers.
/// </summary>
internal interface IModelSource : IAsyncDisposable
{
    /// <summary>
    /// Gets where the answers come from.
    /// </summary>
    ModelDescription Description { get; }

    /// <summary>
    /// Gets ready for a run.
    /// </summary>
    /// <param name="run">The name of the run.</param>
    /// <param name="scenario">The name of the scenario that runs.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>
    /// The model that answers the agent during the run, and the form of the tool calls that its answers need: the form in which a recording
    /// was made, <c>text</c> or <c>native</c>; <see langword="null"/> when the answers fit the form that the settings choose.
    /// The model is <see langword="null"/> for the run of a workflow, which calls none.
    /// </returns>
    /// <exception cref="EvaluationException">The source has no answers for the scenario.</exception>
    Task<(ILanguageModel? Model, string? ToolCalls)> BeginAsync(string run, string scenario, CancellationToken cancellationToken);

    /// <summary>
    /// Keeps what the source recorded of a run that ended.
    /// </summary>
    /// <param name="run">The name of the run.</param>
    /// <param name="layout">The directories of the run.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>A task that completes when the record is written.</returns>
    Task EndAsync(string run, RunLayout layout, CancellationToken cancellationToken);
}
