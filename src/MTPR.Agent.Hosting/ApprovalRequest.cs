using MTPR.Agent.Core.Models.Repositories;

namespace MTPR.Agent.Hosting;

/// <summary>
/// A request of a run for the approval of the user: the permissions left the decision about an action to the user.
/// </summary>
/// <param name="Id">The identifier of the request, unique in its session.</param>
/// <param name="Run">The run that asks.</param>
/// <param name="Action">What the run wants to do, such as the name of a tool.</param>
/// <param name="Details">What exactly it wants to do, in words for the user.</param>
/// <param name="RequestedAt">When the run asked.</param>
/// <param name="ExpiresAt">When the request counts as denied if nobody answered it; <see langword="null"/> when it waits until the run stops.</param>
public sealed record ApprovalRequest(string Id, string Run, string Action, string Details, DateTimeOffset RequestedAt, DateTimeOffset? ExpiresAt)
{
    /// <summary>
    /// Gets the changes of files that the run makes once the request is approved; empty when it changes none, or when they are not known before.
    /// </summary>
    public IReadOnlyList<FileChange> Changes { get; init; } = [];
}
