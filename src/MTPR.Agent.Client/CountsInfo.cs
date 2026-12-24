namespace MTPR.Agent.Client;

/// <summary>
/// What a run counted up to an event. The agent counts, so that an application that shows the run while it works shows what the usage
/// of the run says at its end; an application that counts the events itself gets other numbers.
/// </summary>
/// <param name="ModelCalls">The calls of the model that were answered, with the calls that a review of the change made.</param>
/// <param name="ModelRetries">The calls of the model that were repeated after a failure.</param>
/// <param name="ToolCalls">
/// The calls of tools that ended, with the calls that were not let through. The steps of <c>verify_change</c> count, and its own call does not.
/// </param>
/// <param name="DeniedCalls">
/// The calls of tools that were not let through: by the permissions, by a client that was asked, or by a policy that holds whatever
/// the permissions say, such as the one that keeps the agent inside its workspace.
/// </param>
public sealed record CountsInfo(int ModelCalls, int ModelRetries, int ToolCalls, int DeniedCalls);
