namespace MTPR.Agent.Presentation.Chat;

/// <summary>
/// How far a tool call is, and how it ended.
/// </summary>
public enum ToolCallState
{
    /// <summary>The tool works, or waits for the approval of the user.</summary>
    Running,

    /// <summary>The tool did what it was called for.</summary>
    Succeeded,

    /// <summary>The tool could not do it, or found that something fails, such as a test.</summary>
    Failed,

    /// <summary>The call was not allowed.</summary>
    Denied,

    /// <summary>The run ended, or the connection to it was lost, while the tool worked.</summary>
    Stopped,
}
