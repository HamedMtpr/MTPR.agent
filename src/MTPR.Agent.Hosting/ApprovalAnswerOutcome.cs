namespace MTPR.Agent.Hosting;

/// <summary>
/// What became of an answer to a request for approval.
/// </summary>
public enum ApprovalAnswerOutcome
{
    /// <summary>
    /// The answer decided the request.
    /// </summary>
    Accepted,

    /// <summary>
    /// The request no longer waits: it was answered before, it expired, or its run stopped.
    /// </summary>
    NotWaiting,

    /// <summary>
    /// The run has no request with the identifier.
    /// </summary>
    NotFound,
}
