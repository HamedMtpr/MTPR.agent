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
    /// What is safe runs without asking: changing and creating text files, building, and running tests. What is risky asks the user, because it
    /// loses something, reaches further than the task or is chosen freely by the agent: deleting and moving files, changing the version of a package,
    /// changing the repository with Git, commands, and tools of extensions that change files.
    /// </summary>
    Automatic,

    /// <summary>
    /// Nothing is changed and no command runs: calls that change files, run commands or belong to an extension are denied.
    /// A coding run that changed nothing then completes with its answer, because it has nothing to build, test or review.
    /// </summary>
    ReadOnly,

    /// <summary>Every call runs without asking. Only rules that deny or ask restrict the agent.</summary>
    Autonomous,
}
