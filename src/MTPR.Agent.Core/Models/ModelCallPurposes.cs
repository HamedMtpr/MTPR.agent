namespace MTPR.Agent.Core.Models;

/// <summary>
/// What a model call is for. The audit log records it with the call, so that a report can tell the calls of the agent loop
/// from the calls of the independent reviewer.
/// </summary>
public static class ModelCallPurposes
{
    /// <summary>
    /// A call of the agent loop, which decides the next step of a task.
    /// </summary>
    public const string Agent = "agent";

    /// <summary>
    /// A call of the independent reviewer, which reviews the changes of a task.
    /// </summary>
    public const string Review = "review";
}
