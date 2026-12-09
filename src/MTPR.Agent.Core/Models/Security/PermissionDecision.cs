namespace MTPR.Agent.Core.Models.Security;

/// <summary>
/// What the permissions say about a tool call. A later value is more restrictive than an earlier one.
/// </summary>
public enum PermissionDecision
{
    /// <summary>The call runs without asking the user.</summary>
    Allow,

    /// <summary>The call runs after the user approved it.</summary>
    Ask,

    /// <summary>The call does not run.</summary>
    Deny,
}
