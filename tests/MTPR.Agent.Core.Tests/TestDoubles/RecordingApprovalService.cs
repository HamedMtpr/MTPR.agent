using MTPR.Agent.Core.Abstractions;

namespace MTPR.Agent.Core.Tests.TestDoubles;

public sealed class RecordingApprovalService(bool approved = true) : IApprovalService
{
    public List<(string Action, string Details)> Requests { get; } = [];

    public Task<bool> RequestApprovalAsync(string action, string details, CancellationToken cancellationToken)
    {
        Requests.Add((action, details));

        return Task.FromResult(approved);
    }
}
