using MTPR.Agent.Core.Models.Engineering;

namespace MTPR.Agent.Core.Abstractions.Engineering;

/// <summary>
/// Keeps the checkpoints of engineering tasks, one per task.
/// </summary>
public interface ITaskCheckpointStore
{
    /// <summary>
    /// Saves the checkpoint of a task and replaces its earlier checkpoint.
    /// </summary>
    /// <param name="checkpoint">The state to save.</param>
    /// <param name="cancellationToken">Token used to cancel the call.</param>
    /// <returns>A task that completes when the checkpoint is saved.</returns>
    Task SaveAsync(TaskCheckpoint checkpoint, CancellationToken cancellationToken);

    /// <summary>
    /// Finds the checkpoint of a task.
    /// </summary>
    /// <param name="taskId">The identifier of the task.</param>
    /// <param name="cancellationToken">Token used to cancel the call.</param>
    /// <returns>The checkpoint, or <see langword="null"/> when the task has none.</returns>
    /// <exception cref="InvalidDataException">The checkpoint exists but cannot be understood.</exception>
    Task<TaskCheckpoint?> FindAsync(string taskId, CancellationToken cancellationToken);

    /// <summary>
    /// Lists the checkpoints of all tasks, so that a host can offer to continue them.
    /// </summary>
    /// <param name="cancellationToken">Token used to cancel the call.</param>
    /// <returns>The checkpoints that can be understood, the latest saved first.</returns>
    Task<IReadOnlyList<TaskCheckpoint>> ListAsync(CancellationToken cancellationToken);
}
