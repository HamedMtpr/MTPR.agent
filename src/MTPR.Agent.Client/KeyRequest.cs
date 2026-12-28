namespace MTPR.Agent.Client;

/// <summary>
/// A request to change the key of a provider. It names the key or the environment variable that holds it, and neither of them would say nothing.
/// The provider that the runs call and its address are no part of it, so they stay what they are.
/// </summary>
/// <param name="Key">
/// The key of the service of the provider, which the agent service holds in its memory until it stops and never shows; empty to remove the key
/// of the provider.
/// </param>
/// <param name="KeyVariable">
/// The environment variable of the agent service that holds the key, in place of the key itself. The service keeps the name of the variable for
/// the provider that the runs call, and reads the key again when it starts the next time.
/// </param>
public sealed record KeyRequest(string? Key = null, string? KeyVariable = null);
