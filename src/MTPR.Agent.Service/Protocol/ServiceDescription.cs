namespace MTPR.Agent.Service.Protocol;

/// <summary>
/// What a service says about itself that does not change while it runs.
/// </summary>
/// <param name="Agent">The version of the agent.</param>
/// <param name="Provider">The provider of the agent whose service the runs call.</param>
/// <param name="Address">The address of the service of the provider.</param>
/// <param name="KeySet">Whether the service has a key for the provider.</param>
/// <param name="ApprovalTimeoutSeconds">How long a request for approval waits; <see langword="null"/> when it waits until its run stops.</param>
internal sealed record ServiceDescription(string Agent, string Provider, string Address, bool KeySet, double? ApprovalTimeoutSeconds);
