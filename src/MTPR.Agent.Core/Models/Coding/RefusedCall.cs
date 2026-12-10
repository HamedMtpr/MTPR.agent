namespace MTPR.Agent.Core.Models.Coding;

/// <summary>
/// A tool call of a task that did not run, because the permissions, a policy of the host or the user refused it.
/// </summary>
/// <param name="Tool">The name of the tool.</param>
/// <param name="Arguments">The arguments of the call as JSON on one line, shortened when they are long.</param>
/// <param name="Reason">What the model was told about the refusal, on one line.</param>
public sealed record RefusedCall(string Tool, string Arguments, string Reason);
