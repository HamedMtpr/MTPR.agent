namespace MTPR.Agent.Service.Settings;

/// <summary>
/// The provider that the runs of a service call, as the service shows it. The key itself is never shown.
/// </summary>
/// <param name="Provider">The name of the provider.</param>
/// <param name="Address">The address of the service of the provider.</param>
/// <param name="KeySet">Whether the service has a key for the provider.</param>
/// <param name="KeyVariable">The environment variable of the service that holds the key, when a client named one.</param>
internal sealed record ProviderState(string Provider, string Address, bool KeySet, string? KeyVariable);
