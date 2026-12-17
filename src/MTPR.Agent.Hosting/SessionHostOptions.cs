namespace MTPR.Agent.Hosting;

/// <summary>
/// What every session of a host shares: how long a request for approval waits, and the clock.
/// </summary>
public sealed class SessionHostOptions
{
    /// <summary>
    /// Gets how long a request for approval waits by default: ten minutes.
    /// </summary>
    public static TimeSpan DefaultApprovalTimeout { get; } = TimeSpan.FromMinutes(10);

    /// <summary>
    /// Gets how long a request for approval waits for an answer. A request that nobody answers in time counts as denied.
    /// <see cref="Timeout.InfiniteTimeSpan"/> waits until the run stops.
    /// </summary>
    public TimeSpan ApprovalTimeout { get; init; } = DefaultApprovalTimeout;

    /// <summary>
    /// Gets the clock of the events, of the requests for approval and of the audit logs.
    /// </summary>
    public TimeProvider TimeProvider { get; init; } = TimeProvider.System;
}
