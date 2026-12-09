namespace MTPR.Agent.Core.Models.Security;

/// <summary>
/// What the permissions say about one tool call, and why.
/// </summary>
/// <param name="Decision">Whether the call runs, runs after approval, or does not run.</param>
/// <param name="Access">What the call does to the environment of the agent.</param>
/// <param name="Reason">The rule or the mode that decided, written for the user and for the model.</param>
public sealed record PermissionEvaluation(PermissionDecision Decision, ToolAccess Access, string Reason);
