using MTPR.Agent.Core.Models.Agents;

namespace MTPR.Agent.Core.Abstractions.Agents;

/// <summary>
/// Saves the state of a task while it runs and when its run ends, so that the task can be continued after an interruption.
/// </summary>
public interface IRunCheckpointer
{
    /// <summary>
    /// Saves the state of the task.
    /// </summary>
    /// <param name="task">The task that runs.</param>
    /// <param name="result">The outcome of the run, or <see langword="null"/> while the run is in progress.</param>
    /// <param name="iteration">The number of loop iterations that the run has used.</param>
    /// <param name="cancellationToken">Token used to cancel the call.</param>
    /// <returns>A task that completes when the state is saved.</returns>
    Task SaveAsync(IAgentTask task, AgentResult? result, int iteration, CancellationToken cancellationToken);
}
