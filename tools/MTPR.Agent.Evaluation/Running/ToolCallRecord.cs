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
}
