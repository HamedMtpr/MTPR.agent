namespace MTPR.Agent.Core.Abstractions.Agents;

/// <summary>
/// Builds the additional context that is appended to the instructions of a run.
/// </summary>
public interface IContextBuilder
{
    /// <summary>
    /// Builds the context for a task.
    /// </summary>
    /// <param name="task">The task that is about to run.</param>
    /// <param name="cancellationToken">Token used to cancel the call.</param>
    /// <returns>The text to append to the instructions, or an empty string when there is none.</returns>
    Task<string> BuildAsync(IAgentTask task, CancellationToken cancellationToken);
}
