namespace MTPR.Agent.Core.Models.Coding;

/// <summary>
/// How critical a review issue is.
/// </summary>
public enum ReviewSeverity
{
    /// <summary>
    /// The issue is minor and does not require immediate action.
    /// </summary>
    Info,

    /// <summary>
    /// The issue should be addressed but does not block completion.
    /// </summary>
    Warning,

    /// <summary>
    /// The issue must be fixed before the task can be completed.
    /// </summary>
    Error
}
