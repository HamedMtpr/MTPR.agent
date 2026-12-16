namespace MTPR.Agent.Hosting;

/// <summary>
/// A run asks for the approval of the user, and waits for an answer.
/// </summary>
/// <param name="Sequence">The number of the event in its session.</param>
/// <param name="Time">When the run asked.</param>
/// <param name="Run">The run.</param>
/// <param name="Request">The request.</param>
public sealed record ApprovalRequestedEvent(long Sequence, DateTimeOffset Time, string Run, ApprovalRequest Request)
    : SessionEvent(Sequence, Time, Run);
