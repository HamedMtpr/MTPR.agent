using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Models.Repositories;

namespace MTPR.Agent.Core.Tests.TestDoubles;

public sealed class RecordingApprovalService(bool approved = true) : IApprovalService
{
    public List<(string Action, string Details)> Requests { get; } = [];

    /// <summary>
    /// Gets the changes that each request showed. A request without changes showed none.
    /// </summary>
    public List<IReadOnlyList<FileChange>> Changes { get; } = [];

    /// <summary>
    /// Gets or sets what happens in the workspace while a request waits for its answer.
    /// </summary>
    public Action? WhileWaiting { get; set; }

    public Task<bool> RequestApprovalAsync(string action, string details, CancellationToken cancellationToken) =>
        RequestApprovalAsync(action, details, [], cancellationToken);

    public Task<bool> RequestApprovalAsync(
        string action,
        string details,
        IReadOnlyList<FileChange> changes,
        CancellationToken cancellationToken)
    {
        Requests.Add((action, details));
        Changes.Add(changes);
        WhileWaiting?.Invoke();

        return Task.FromResult(approved);
    }
}
