namespace MTPR.Agent.Core.Options;

/// <summary>
/// Settings that control how engineering tasks are started, saved and completed.
/// </summary>
public sealed class EngineeringOptions
{
    /// <summary>
    /// Gets the absolute directory that keeps the checkpoints of the tasks.
    /// </summary>
    public string CheckpointDirectory { get; }

    /// <summary>
    /// Gets a value indicating whether the tests run before the first change of a task whose kind needs to know what worked before.
    /// </summary>
    public bool RunBaselineTests { get; }

    /// <summary>
    /// Gets a value indicating whether a task can only be completed after a pull request was prepared for its changes.
    /// </summary>
    public bool RequirePullRequest { get; }

    /// <summary>
    /// Gets the clock that dates the checkpoints.
    /// </summary>
    public TimeProvider TimeProvider { get; }

    /// <summary>
    /// Initializes the options.
    /// </summary>
    /// <param name="checkpointDirectory">The directory that keeps the checkpoints of the tasks. It must lie outside the workspace.</param>
    /// <param name="runBaselineTests">
    /// Whether the tests run before the first change of a refactoring, a migration, a dependency upgrade or a test generation task.
    /// Without that run such a task can only be completed when the agent itself ran every test before its first change.
    /// </param>
    /// <param name="requirePullRequest">Whether a task can only be completed after a pull request was prepared for its changes.</param>
    /// <param name="timeProvider">The clock that dates the checkpoints; the system clock when omitted.</param>
    public EngineeringOptions(
        string checkpointDirectory,
        bool runBaselineTests = true,
        bool requirePullRequest = false,
        TimeProvider? timeProvider = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(checkpointDirectory);

        CheckpointDirectory = Path.GetFullPath(checkpointDirectory);
        RunBaselineTests = runBaselineTests;
        RequirePullRequest = requirePullRequest;
        TimeProvider = timeProvider ?? TimeProvider.System;
    }
}
