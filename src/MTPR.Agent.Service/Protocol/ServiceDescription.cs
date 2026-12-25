namespace MTPR.Agent.Service.Protocol;

/// <summary>
/// What a service says about itself that does not change while it runs.
/// </summary>
/// <param name="Agent">The version of the agent.</param>
/// <param name="ApprovalTimeoutSeconds">How long a request for approval waits; <see langword="null"/> when it waits until its run stops.</param>
internal sealed record ServiceDescription(string Agent, double? ApprovalTimeoutSeconds);
