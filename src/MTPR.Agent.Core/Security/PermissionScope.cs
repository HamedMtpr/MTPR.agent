using MTPR.Agent.Core.Models.Security;

namespace MTPR.Agent.Core.Security;

/// <summary>
/// Carries what was decided about the tool call that is running to the approval requests that the call makes.
/// The decision follows the flow of the call, so a call that runs at the same time does not see it.
/// </summary>
internal sealed class PermissionScope
{
    private readonly AsyncLocal<ActiveCall?> current = new();

    /// <summary>
    /// Gets the tool call that is running in this flow, or <see langword="null"/> outside of a call.
    /// </summary>
    public ActiveCall? Current => current.Value;

    /// <summary>
    /// Makes a call the running one until the result is disposed.
    /// </summary>
    public IDisposable Enter(string tool, PermissionDecision decision)
    {
        var previous = current.Value;

        current.Value = new(tool, decision);

        return new Exit(this, previous);
    }

    /// <summary>
    /// The tool call that is running, and what was decided about it.
    /// </summary>
    internal sealed record ActiveCall(string Tool, PermissionDecision Decision)
    {
        /// <summary>
        /// Gets or sets what restricts the files that the call is about to change more than the call itself; <see langword="null"/> when nothing does.
        /// </summary>
        public PermissionEvaluation? Restriction { get; set; }
    }

    private sealed class Exit(PermissionScope scope, ActiveCall? previous) : IDisposable
    {
        public void Dispose() => scope.current.Value = previous;
    }
}
