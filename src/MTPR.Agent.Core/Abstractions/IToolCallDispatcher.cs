using MTPR.Agent.Core.Models;

namespace MTPR.Agent.Core.Abstractions;

/// <summary>
/// Runs a call of a tool as the runner runs every call of its model: through the executor of every tool call, with its budget, its permissions,
/// its approvals, the removal of secrets and the audit log, reported as events, and recorded for the reviewer when it is refused.
/// A composite tool runs its steps through it, so that a step is allowed or refused on its own. It runs the steps that the tool declares
/// and no other call.
/// </summary>
public interface IToolCallDispatcher
{
    /// <summary>
    /// Runs a call.
    /// </summary>
    /// <param name="call">
    /// The call, of one of the steps that the composite tool declares. The dispatcher records it as a step of the composite call that it serves.
    /// </param>
    /// <param name="cancellationToken">Token used to cancel the call.</param>
    /// <returns>The result of the call.</returns>
    /// <exception cref="InvalidOperationException">The call names a tool that is not one of the steps that the composite tool declares.</exception>
    Task<ToolResult> DispatchAsync(ToolCall call, CancellationToken cancellationToken);
}
