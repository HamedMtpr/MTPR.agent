namespace MTPR.Agent.Hosting;

/// <summary>
/// A client answered a request for approval.
/// </summary>
/// <param name="Sequence">The number of the event in its session.</param>
/// <param name="Time">When the answer came.</param>
/// <param name="Run">The run.</param>
/// <param name="Approval">The identifier of the request.</param>
/// <param name="Approved">Whether the action is approved.</param>
/// <param name="Client">The client that answered.</param>
public sealed record ApprovalAnsweredEvent(long Sequence, DateTimeOffset Time, string Run, string Approval, bool Approved, string Client)
    : SessionEvent(Sequence, Time, Run);
