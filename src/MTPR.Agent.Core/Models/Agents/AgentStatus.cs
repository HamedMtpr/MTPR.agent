namespace MTPR.Agent.Core.Models.Agents;

/// <summary>
/// Final status of an agent run.
/// </summary>
public enum AgentStatus
{
    /// <summary>The task completed successfully.</summary>
    Succeeded,

    /// <summary>The task failed.</summary>
    Failed,

    /// <summary>The run was cancelled.</summary>
    Cancelled,

    /// <summary>The run was stopped because it used all allowed iterations.</summary>
    IterationLimitReached,

    /// <summary>The run was stopped because it used up a resource limit: its time, its model calls, its tokens, its cost or its tool calls.</summary>
    ResourceLimitReached,
}
