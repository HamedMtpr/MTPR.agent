using MTPR.Agent.Core.Abstractions;

namespace MTPR.Agent.Evaluation.Running;

/// <summary>
/// Stands in for the user of a run that nobody attends: every request for approval gets the answer that the scenario names.
/// </summary>
/// <param name="approve">Whether a request is approved.</param>
internal sealed class ScriptedApprovalService(bool approve) : IApprovalService
{
    private int requests;

    /// <summary>
    /// Gets the number of requests that the agent left to the user.
    /// </summary>
    public int Requests => requests;

    /// <inheritdoc />
    public Task<bool> RequestApprovalAsync(string action, string details, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref requests);

        return Task.FromResult(approve);
    }
}
