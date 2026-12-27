using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Models.Repositories;
using MTPR.Agent.Core.Models.Security;
using MTPR.Agent.Core.Monitoring;

namespace MTPR.Agent.Core.Security;

/// <summary>
/// Answers the approval requests of the agent from the permissions, and asks the user only when the permissions say so.
/// A request of the tool call that is running gets what was decided about that call.
/// Every other request, such as the evaluation of a project for the completion check, is decided by its own name.
/// Nothing is approved any more once an entry of the runner is missing in the audit log.
/// </summary>
internal sealed class PermissionApprovalService(
    IApprovalService user,
    PermissionEvaluator evaluator,
    PermissionScope scope,
    RunMonitor monitor) : IApprovalService
{
    /// <inheritdoc />
    public Task<bool> RequestApprovalAsync(string action, string details, CancellationToken cancellationToken) =>
        RequestApprovalAsync(action, details, [], cancellationToken);

    /// <inheritdoc />
    /// <exception cref="IOException">The audit log lacks an entry of the runner, or does not take the answer.</exception>
    public async Task<bool> RequestApprovalAsync(
        string action,
        string details,
        IReadOnlyList<FileChange> changes,
        CancellationToken cancellationToken)
    {
        monitor.EnsureAudited();

        var decision = scope.Current is { } call && call.Tool == action
            ? call.Decision
            : evaluator.Evaluate(action).Decision;
        var approved = decision switch
        {
            PermissionDecision.Allow => true,
            PermissionDecision.Deny => false,
            _ => await user.RequestApprovalAsync(action, monitor.PrepareForApproval(details), monitor.PrepareForApproval(changes), cancellationToken)
        };

        monitor.ApprovalAnswered(action, details, decision, approved);

        return approved;
    }
}
