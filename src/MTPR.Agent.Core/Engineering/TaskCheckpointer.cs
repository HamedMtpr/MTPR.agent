using MTPR.Agent.Core.Abstractions.Agents;
using MTPR.Agent.Core.Abstractions.Engineering;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Models.Engineering;

namespace MTPR.Agent.Core.Engineering;

/// <summary>
/// Keeps the checkpoint of the one engineering task that a session works on: it starts the task or restores it from its checkpoint,
/// and saves the state of the session while the task runs.
/// </summary>
/// <param name="store">Keeps the checkpoints.</param>
/// <param name="session">The state of the task that is saved and restored.</param>
/// <param name="timeProvider">The clock that dates the checkpoints.</param>
public sealed class TaskCheckpointer(ITaskCheckpointStore store, CodingSession session, TimeProvider timeProvider) : IRunCheckpointer
{
    private TaskCheckpoint? current;
    private int earlierIterations;

    /// <summary>
    /// Starts a new task and saves its first checkpoint, so that the task can be continued even when its first run is interrupted.
    /// </summary>
    /// <param name="task">The task to start.</param>
    /// <param name="cancellationToken">Token used to cancel the call.</param>
    /// <returns>A task that completes when the checkpoint is saved.</returns>
    /// <exception cref="InvalidOperationException">A task with the identifier already has a checkpoint.</exception>
    public async Task BeginAsync(EngineeringTask task, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(task);

        if (await store.FindAsync(task.Id, cancellationToken) is not null)
        {
            throw new InvalidOperationException(
                $"A task with the identifier '{task.Id}' already has a checkpoint. Continue that task, or start this one with another identifier.");
        }

        var now = timeProvider.GetUtcNow();

        session.SetTaskKind(task.Kind);
        current = new(task.Id, task.Description, task.Kind, task.Target, null, string.Empty, 1, 0, now, now, [], string.Empty, [], null, [], [], null);

        await store.SaveAsync(current, cancellationToken);
    }

    /// <summary>
    /// Restores the session from the checkpoint of a task, so that a new run can continue the task.
    /// </summary>
    /// <param name="taskId">The identifier of the task.</param>
    /// <param name="cancellationToken">Token used to cancel the call.</param>
    /// <returns>The task as it was started.</returns>
    /// <exception cref="InvalidOperationException">The task has no checkpoint, or it is complete.</exception>
    /// <exception cref="InvalidDataException">The checkpoint cannot be understood.</exception>
    public async Task<EngineeringTask> ResumeAsync(string taskId, CancellationToken cancellationToken)
    {
        var checkpoint = await store.FindAsync(taskId, cancellationToken)
            ?? throw new InvalidOperationException($"No checkpoint of a task with the identifier '{taskId}' exists.");

        if (checkpoint.Status == AgentStatus.Succeeded)
        {
            throw new InvalidOperationException($"The task '{taskId}' is complete; there is nothing to continue.");
        }

        session.SetTaskKind(checkpoint.Kind);
        session.Restore(
            checkpoint.Plan,
            checkpoint.ProgressNotes,
            checkpoint.ChangedPaths,
            checkpoint.ReviewBaseCommit,
            checkpoint.TestRuns,
            checkpoint.PackageUpgrades,
            describeOutcome(checkpoint));
        earlierIterations = checkpoint.Iterations;
        current = checkpoint with
        {
            Status = null,
            Summary = string.Empty,
            Runs = checkpoint.Runs + 1,
            UpdatedAt = timeProvider.GetUtcNow(),
            PullRequest = null
        };

        await store.SaveAsync(current, cancellationToken);

        return new(checkpoint.Description, checkpoint.Kind, checkpoint.Target, checkpoint.Id);
    }

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">No task was started or restored.</exception>
    public async Task SaveAsync(IAgentTask task, AgentResult? result, int iteration, CancellationToken cancellationToken)
    {
        var started = current ?? throw new InvalidOperationException("The state of a task is saved after the task was started or restored.");

        current = started with
        {
            Status = result?.Status,
            Summary = result?.Summary ?? string.Empty,
            Iterations = earlierIterations + iteration,
            UpdatedAt = timeProvider.GetUtcNow(),
            Plan = session.Plan,
            ProgressNotes = session.ProgressNotes,
            ChangedPaths = [.. session.ChangedPaths.Distinct(StringComparer.Ordinal)],
            ReviewBaseCommit = session.ReviewBaseCommit,
            TestRuns = [.. session.TestRuns],
            PackageUpgrades = [.. session.PackageUpgrades],
            PullRequest = session.PullRequest
        };

        await store.SaveAsync(current, cancellationToken);
    }

    private static string describeOutcome(TaskCheckpoint checkpoint) =>
        checkpoint.Status is { } status
            ? $"It ended with {status}: {checkpoint.Summary}"
            : "It was interrupted before it ended.";
}
