namespace MTPR.Agent.Client;

/// <summary>
/// What a check of the connection to the provider found: the service sent one short request to the model of its settings.
/// </summary>
/// <param name="Succeeded">Whether the model answered.</param>
/// <param name="Provider">The provider that was called.</param>
/// <param name="Address">The address that was called.</param>
/// <param name="Model">The model of the settings; <see langword="null"/> when the settings cannot be used, and nothing was sent.</param>
/// <param name="KeySet">Whether the request carried a key.</param>
/// <param name="Seconds">How long the answer took.</param>
/// <param name="Finding">What was found, in words for the user.</param>
public sealed record CheckInfo(bool Succeeded, string Provider, string Address, string? Model, bool KeySet, double Seconds, string Finding)
{
    /// <summary>
    /// Gets which key the request carried, as <see cref="ServiceInfo.KeyRevision"/> says it; <see langword="null"/> when it carried none, and
    /// from a service of an earlier version, which does not say it.
    /// </summary>
    public string? KeyRevision { get; init; }
}
