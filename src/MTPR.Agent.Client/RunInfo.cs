namespace MTPR.Agent.Client;

/// <summary>
/// A run of a session.
/// </summary>
/// <param name="Id">The identifier of the run in its session.</param>
/// <param name="Session">The session of the run.</param>
/// <param name="Task">What the run works on.</param>
/// <param name="Client">The client that started the run.</param>
/// <param name="StartedAt">When the run started.</param>
/// <param name="State"><c>running</c> or <c>ended</c>.</param>
/// <param name="Result">How the run ended; <see langword="null"/> while it runs.</param>
/// <param name="PendingApprovals">The requests for approval that wait for an answer.</param>
public sealed record RunInfo(
    string Id,
    string Session,
    TaskInfo Task,
    string Client,
    DateTimeOffset StartedAt,
    string State,
    ResultInfo? Result,
    IReadOnlyList<ApprovalInfo> PendingApprovals);
