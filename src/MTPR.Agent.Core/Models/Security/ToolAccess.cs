namespace MTPR.Agent.Core.Models.Security;

/// <summary>
/// What a tool call does to the environment of the agent.
/// </summary>
public enum ToolAccess
{
    /// <summary>The call reads files or the history of the repository.</summary>
    Read,

    /// <summary>The call creates, changes, moves or deletes files, or changes what the repository records.</summary>
    Write,

    /// <summary>The call runs a command, a build or tests, which executes code of the workspace.</summary>
    Execute,

    /// <summary>The call changes only what the agent keeps about its task, such as the plan, the notes and the review.</summary>
    State,

    /// <summary>The call runs a tool of an extension that does not say that it changes files, or a tool that is not known.</summary>
    Extension,
}
