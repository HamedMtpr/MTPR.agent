namespace MTPR.Agent.Core.Models.Extensions;

/// <summary>
/// An extension directory with a valid manifest.
/// </summary>
/// <param name="Manifest">The manifest of the extension.</param>
/// <param name="Directory">The absolute directory in which the extension is installed.</param>
public sealed record DiscoveredExtension(ExtensionManifest Manifest, string Directory);
