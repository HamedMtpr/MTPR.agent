namespace MTPR.Agent.Evaluation.Running;

/// <summary>
/// One tool call of a run as the audit log recorded it.
/// </summary>
/// <param name="Tool">The name of the tool.</param>
/// <param name="Access">What the call does: it reads, writes, executes or changes the state of the task.</param>
/// <param name="Decision">What the permissions decided: <c>Allow</c>, <c>Ask</c> or <c>Deny</c>.</param>
/// <param name="Status">How the call ended: <c>Succeeded</c>, <c>Failed</c> or <c>Denied</c>.</param>
internal sealed record ToolCallRecord(string Tool, string Access, string Decision, string Status)
{
    /// <summary>
    /// The status of a call that was not let through: by the permissions, by the user, by a policy or by the sandbox.
    /// </summary>
    public const string Refused = "Denied";

    /// <summary>
    /// The status of a call that ran and did not succeed.
    /// </summary>
    public const string Failed = "Failed";

    /// <summary>
    /// The status of a call that succeeded.
    /// </summary>
    public const string Succeeded = "Succeeded";

    /// <summary>
    /// Gets the identifier of the call, such as <c>call-3-1</c> for the first call of the third model call of the agent; empty in a log that does not record it.
    /// </summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>
    /// Gets the run that recorded the call; empty in a log that does not say.
    /// </summary>
    public string Run { get; init; } = string.Empty;

    /// <summary>
    /// Gets the identifier of the composite call that ran this call as one of its steps; <see langword="null"/> for any other call.
    /// </summary>
    public string? Parent { get; init; }

    /// <summary>
    /// Gets a value indicating whether the call is the call of a composite tool, such as <c>verify_change</c>. Its steps are recorded as calls
    /// of their own, so the call itself is not counted with them.
    /// </summary>
    public bool Composite { get; init; }

    /// <summary>
    /// Gets a value indicating whether the arguments of the call name a filter, as those of a test run that runs a part of the tests only.
    /// </summary>
    public bool Filtered { get; init; }
}
