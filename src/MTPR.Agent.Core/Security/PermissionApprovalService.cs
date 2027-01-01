using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Models.Repositories;
using MTPR.Agent.Core.Models.Security;
using MTPR.Agent.Core.Monitoring;

namespace MTPR.Agent.Core.Security;

/// <summary>
/// Answers the approval requests of the agent from the permissions, and asks the user only when the permissions say so.
/// A request of the tool call that is running gets what was decided about that call.
/// Every other request, such as the evaluation of a project for the completion check, is decided by its own name.
/// A rule for the path of a file that the request would change can restrict it further, also when the call does not name the file.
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

        var decision = decide(action, changes);
        var approved = decision switch
        {
            PermissionDecision.Allow => true,
            PermissionDecision.Deny => false,
            _ => await user.RequestApprovalAsync(action, monitor.PrepareForApproval(details), monitor.PrepareForApproval(changes), cancellationToken)
        };

        monitor.ApprovalAnswered(action, details, decision, approved);

        return approved;
    }

    private PermissionDecision decide(string action, IReadOnlyList<FileChange> changes)
    {
        var call = scope.Current is { } running && running.Tool == action ? running : null;
        var decision = call?.Decision ?? evaluator.Evaluate(action).Decision;

        if (evaluator.FindRestriction(action, changes) is not { } restriction || restriction.Decision <= decision)
        {
            return decision;
        }

        call?.Restriction = restriction;

        return restriction.Decision;
    }
}
