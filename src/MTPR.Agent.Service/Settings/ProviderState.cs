namespace MTPR.Agent.Service.Settings;

/// <summary>
/// The provider that the runs of a service call, as the service shows it. The key itself is never shown.
/// </summary>
/// <param name="Provider">The name of the provider.</param>
/// <param name="Address">The address of the service of the provider.</param>
/// <param name="KeyRevision">
/// What tells the key of the provider from the keys before and after it; <see langword="null"/> when the service has no key for the provider.
/// </param>
/// <param name="KeyVariable">The environment variable of the service that holds the key, when a client named one.</param>
internal sealed record ProviderState(string Provider, string Address, string? KeyRevision, string? KeyVariable)
{
    /// <summary>
    /// Gets whether the service has a key for the provider.
    /// </summary>
    public bool KeySet => KeyRevision is not null;
}
