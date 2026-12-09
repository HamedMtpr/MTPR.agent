namespace MTPR.Agent.Core.Models.Security;

/// <summary>
/// What happens to a tool call that no rule decides.
/// </summary>
public enum PermissionMode
{
    /// <summary>Calls that change files or run commands ask the user. Every other call runs.</summary>
    Default,

    /// <summary>Calls that change files run without asking. Calls that run commands ask the user.</summary>
    AcceptEdits,

    /// <summary>
    /// Nothing is changed and no command runs: calls that change files, run commands or belong to an extension are denied.
    /// A coding run that changed nothing then completes with its answer, because it has nothing to build, test or review.
    /// </summary>
    ReadOnly,

    /// <summary>Every call runs without asking. Only rules that deny or ask restrict the agent.</summary>
    Autonomous,
}
