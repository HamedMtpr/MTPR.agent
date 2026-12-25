namespace MTPR.Agent.Client;

/// <summary>
/// A request to choose the provider that the runs of a service call from now on.
/// </summary>
/// <param name="Provider">The name of the provider.</param>
/// <param name="Address">The address of the service of the provider, or of a server that stands in for it; the address of the provider itself when omitted.</param>
/// <param name="Key">
/// The key of the service of the provider, which the agent service holds in its memory until it stops and never shows; empty to remove the key
/// of the provider. Without a key and without a variable, the key of the provider stays what it is.
/// </param>
/// <param name="KeyVariable">The environment variable of the agent service that holds the key, in place of the key itself.</param>
public sealed record ProviderRequest(string Provider, string? Address = null, string? Key = null, string? KeyVariable = null);
