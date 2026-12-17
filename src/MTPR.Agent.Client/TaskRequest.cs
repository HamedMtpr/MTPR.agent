namespace MTPR.Agent.Client;

/// <summary>
/// A task for a run.
/// </summary>
/// <param name="Kind"><c>coding</c>, <c>engineering</c> or <c>continuation</c>.</param>
/// <param name="Text">The task as the user wrote it; empty for a continuation.</param>
/// <param name="EngineeringKind">The kind of an engineering task, such as <c>bugFix</c>; <c>general</c> when omitted.</param>
/// <param name="Target">The project or solution with which an engineering task is verified; the agent finds it when omitted.</param>
/// <param name="Identifier">The identifier of an engineering task, or of the task that a continuation continues.</param>
public sealed record TaskRequest(string Kind, string Text = "", string? EngineeringKind = null, string? Target = null, string? Identifier = null)
{
    /// <summary>
    /// Creates a coding task.
    /// </summary>
    public static TaskRequest Coding(string text) => new("coding", text);

    /// <summary>
    /// Creates an engineering task.
    /// </summary>
    public static TaskRequest Engineering(string text, string? kind = null, string? target = null, string? identifier = null) =>
        new("engineering", text, kind, target, identifier);

    /// <summary>
    /// Creates the continuation of an engineering task.
    /// </summary>
    public static TaskRequest Continuation(string identifier) => new("continuation", Identifier: identifier);
}
