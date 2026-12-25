namespace MTPR.Agent.Client;

/// <summary>
/// A provider of the agent that a service can call.
/// </summary>
/// <param name="Name">The name of the provider, such as <c>gapgpt</c> or <c>local</c>.</param>
/// <param name="Address">The address of the service of the provider, as the provider names it by default.</param>
/// <param name="NeedsKey">Whether the service of the provider asks for a key; a local server does not.</param>
public sealed record ProviderInfo(string Name, string Address, bool NeedsKey);
