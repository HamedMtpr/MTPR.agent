namespace MTPR.Agent.Core.Models.Extensions;

/// <summary>
/// Outcome of scanning the extension directories.
/// </summary>
/// <param name="Extensions">The extensions with a valid manifest, in discovery order.</param>
/// <param name="Rejected">The extension directories that cannot be used.</param>
public sealed record ExtensionScanResult(
    IReadOnlyList<DiscoveredExtension> Extensions,
    IReadOnlyList<RejectedExtension> Rejected);
