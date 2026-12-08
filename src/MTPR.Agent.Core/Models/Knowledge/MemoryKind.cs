namespace MTPR.Agent.Core.Models.Knowledge;

/// <summary>
/// Origin of an entry in the memory of the agent.
/// </summary>
public enum MemoryKind
{
    /// <summary>A note that the agent stored on purpose.</summary>
    Note,

    /// <summary>The task and the outcome of an earlier run.</summary>
    Run,
}
