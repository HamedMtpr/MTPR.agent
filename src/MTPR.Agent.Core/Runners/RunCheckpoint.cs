using MTPR.Agent.Core.Abstractions.Agents;
using MTPR.Agent.Core.Models.Agents;

namespace MTPR.Agent.Core.Runners;

/// <summary>
/// Saves the state of a task for a runner. A checkpoint that cannot be written is reported and never stops the work or changes its outcome.
/// </summary>
internal static class RunCheckpoint
{
    /// <param name="checkpointer">Saves the state.</param>
    /// <param name="logger">Receives whether the state of a finished run was saved, and every failure.</param>
    /// <param name="task">The task that runs.</param>
    /// <param name="result">The outcome of the run, or <see langword="null"/> while the run is in progress.</param>
    /// <param name="iteration">The number of loop iterations that the run has used.</param>
    public static async Task SaveAsync(IRunCheckpointer checkpointer, IAgentLogger logger, IAgentTask task, AgentResult? result, int iteration)
    {
        try
        {
            // A cancelled run is saved as well, so the token of the run is not used here.
            await checkpointer.SaveAsync(task, result, iteration, CancellationToken.None);

            if (result is not null)
            {
                logger.Log(new(AgentEventKind.CheckpointSaved, iteration, "The state of the task was saved."));
            }
        }
        catch (Exception exception)
        {
            logger.Log(new(AgentEventKind.CheckpointFailed, iteration, $"The state of the task could not be saved: {exception.Message}"));
        }
    }
}
