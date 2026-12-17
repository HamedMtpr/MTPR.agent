namespace MTPR.Agent.Client;

/// <summary>
/// The types of the events of a session.
/// </summary>
public static class ServiceEventTypes
{
    /// <summary>
    /// A run started.
    /// </summary>
    public const string RunStarted = "run.started";

    /// <summary>
    /// The agent reported what it does.
    /// </summary>
    public const string Agent = "agent";

    /// <summary>
    /// A run asks for the approval of the user.
    /// </summary>
    public const string ApprovalRequested = "approval.requested";

    /// <summary>
    /// A client answered a request for approval.
    /// </summary>
    public const string ApprovalAnswered = "approval.answered";

    /// <summary>
    /// Nobody answered a request for approval in time, so it counts as denied.
    /// </summary>
    public const string ApprovalExpired = "approval.expired";

    /// <summary>
    /// A run ended.
    /// </summary>
    public const string RunEnded = "run.ended";
}
