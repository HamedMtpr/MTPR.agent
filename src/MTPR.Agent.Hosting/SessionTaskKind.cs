namespace MTPR.Agent.Hosting;

/// <summary>
/// What a run of a session works on.
/// </summary>
public enum SessionTaskKind
{
    /// <summary>
    /// A coding task: one run of the agent with the coding workflow.
    /// </summary>
    Coding,

    /// <summary>
    /// An engineering task: a task of a kind with a workflow of its own, whose state is kept in a checkpoint.
    /// </summary>
    Engineering,

    /// <summary>
    /// The continuation of an engineering task from its checkpoint.
    /// </summary>
    Continuation,
}
