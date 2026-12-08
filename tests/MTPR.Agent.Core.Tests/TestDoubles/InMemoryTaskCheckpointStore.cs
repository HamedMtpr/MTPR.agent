using MTPR.Agent.Core.Abstractions.Engineering;
using MTPR.Agent.Core.Models.Engineering;

namespace MTPR.Agent.Core.Tests.TestDoubles;

/// <summary>
/// Keeps checkpoints in memory and remembers every save, so that a test can follow how the state of a task changed.
/// </summary>
public sealed class InMemoryTaskCheckpointStore(params TaskCheckpoint[] existing) : ITaskCheckpointStore
{
    private readonly Dictionary<string, TaskCheckpoint> checkpoints = existing.ToDictionary(checkpoint => checkpoint.Id);

    public List<TaskCheckpoint> Saved { get; } = [];

    public Exception? SaveFailure { get; set; }

    public Task SaveAsync(TaskCheckpoint checkpoint, CancellationToken cancellationToken)
    {
        if (SaveFailure is not null)
        {
            return Task.FromException(SaveFailure);
        }

        checkpoints[checkpoint.Id] = checkpoint;
        Saved.Add(checkpoint);

        return Task.CompletedTask;
    }

    public Task<TaskCheckpoint?> FindAsync(string taskId, CancellationToken cancellationToken) =>
        Task.FromResult(checkpoints.GetValueOrDefault(taskId));

    public Task<IReadOnlyList<TaskCheckpoint>> ListAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<TaskCheckpoint>>([.. checkpoints.Values]);
}
