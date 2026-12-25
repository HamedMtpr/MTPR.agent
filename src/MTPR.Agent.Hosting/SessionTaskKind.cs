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

    /// <summary>
    /// A workflow of the agent, chosen by its name: a routine that runs the tools of the agent without a model.
    /// The protocol of the agent service does not offer it.
    /// </summary>
    Workflow,

    /// <summary>
    /// A message of the conversation of the session: a run of the agent that knows the messages before it, and that ends with its answer
    /// when it changed nothing.
    /// </summary>
    Message,
}
