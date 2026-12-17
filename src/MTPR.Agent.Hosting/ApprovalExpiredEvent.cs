namespace MTPR.Agent.Hosting;

/// <summary>
/// Nobody answered a request for approval in time, so it counts as denied.
/// </summary>
/// <param name="Sequence">The number of the event in its session.</param>
/// <param name="Time">When the request expired.</param>
/// <param name="Run">The run.</param>
/// <param name="Approval">The identifier of the request.</param>
public sealed record ApprovalExpiredEvent(long Sequence, DateTimeOffset Time, string Run, string Approval)
    : SessionEvent(Sequence, Time, Run);
