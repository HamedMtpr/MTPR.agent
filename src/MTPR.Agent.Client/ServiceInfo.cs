namespace MTPR.Agent.Client;

/// <summary>
/// What a service says about itself.
/// </summary>
/// <param name="Protocol">The version of the protocol.</param>
/// <param name="Agent">The version of the agent.</param>
/// <param name="Provider">The provider of the agent whose service the runs call.</param>
/// <param name="Address">The address of the service of the provider.</param>
/// <param name="KeySet">Whether the service has a key for the provider. The key itself is never shown.</param>
/// <param name="Model">The model of the settings in effect; <see langword="null"/> when the settings cannot be used.</param>
/// <param name="ApprovalTimeoutSeconds">How long a request for approval waits for an answer; <see langword="null"/> when it waits until its run stops.</param>
/// <param name="Sessions">The number of open sessions.</param>
public sealed record ServiceInfo(int Protocol, string Agent, string Provider, string Address, bool KeySet, string? Model, double? ApprovalTimeoutSeconds, int Sessions)
{
    /// <summary>
    /// Gets the environment variable of the service that holds the key of the provider, when a client named one; <see langword="null"/> otherwise.
    /// The value of the variable is never shown.
    /// </summary>
    public string? KeyVariable { get; init; }

    /// <summary>
    /// Gets what tells the key of the provider from the keys that the service had for it before and gets later, so that a client learns that
    /// another one replaced the key. The service chooses it at random with every other key, so it says nothing about the key itself.
    /// <see langword="null"/> when the service has no key for the provider, and from a service of an earlier version, which does not say it.
    /// </summary>
    public string? KeyRevision { get; init; }
}
