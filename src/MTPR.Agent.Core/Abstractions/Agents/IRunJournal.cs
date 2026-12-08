using MTPR.Agent.Core.Models.Agents;

namespace MTPR.Agent.Core.Abstractions.Agents;

/// <summary>
/// Receives the outcome of every run, so that later runs can refer to it.
/// </summary>
public interface IRunJournal
{
    /// <summary>
    /// Records a finished run.
    /// </summary>
    /// <param name="task">The task that ran.</param>
    /// <param name="result">The outcome of the run.</param>
    /// <param name="cancellationToken">Token used to cancel the call.</param>
    /// <returns>A task that completes when the run is recorded.</returns>
    Task RecordAsync(IAgentTask task, AgentResult result, CancellationToken cancellationToken);
}
