namespace MTPR.Agent.Client;

/// <summary>
/// The task of a run, as the agent took it.
/// </summary>
/// <param name="Kind"><c>coding</c>, <c>engineering</c> or <c>continuation</c>.</param>
/// <param name="Text">The task as the user wrote it; empty for a continuation.</param>
/// <param name="EngineeringKind">The kind of an engineering task, and <c>general</c> for the other tasks.</param>
/// <param name="Target">The project or solution with which an engineering task is verified; empty when the agent finds it.</param>
/// <param name="Identifier">The identifier of an engineering task, or of the task that a continuation continues; empty for a coding task.</param>
public sealed record TaskInfo(string Kind, string Text, string EngineeringKind, string Target, string Identifier);
