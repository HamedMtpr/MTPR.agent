using MTPR.Agent.Core.Models;

namespace MTPR.Agent.Core.Abstractions;

/// <summary>
/// Runs a call of a tool as the runner runs every call of its model: through the executor of every tool call, with its budget, its permissions,
/// its approvals, the removal of secrets and the audit log, reported as events, and recorded for the reviewer when it is refused.
/// A composite tool runs its steps through it, so that a step is allowed or refused on its own.
/// </summary>
public interface IToolCallDispatcher
{
    /// <summary>
    /// Runs a call.
    /// </summary>
    /// <param name="call">The call. The dispatcher records it as a step of the composite call that it serves.</param>
    /// <param name="cancellationToken">Token used to cancel the call.</param>
    /// <returns>The result of the call.</returns>
    Task<ToolResult> DispatchAsync(ToolCall call, CancellationToken cancellationToken);
}
