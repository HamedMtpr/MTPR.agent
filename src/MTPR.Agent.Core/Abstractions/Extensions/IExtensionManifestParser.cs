using MTPR.Agent.Core.Models.Extensions;

namespace MTPR.Agent.Core.Abstractions.Extensions;

/// <summary>
/// Reads extension manifests.
/// </summary>
public interface IExtensionManifestParser
{
    /// <summary>
    /// Reads the content of a manifest file.
    /// </summary>
    /// <param name="json">The JSON text of the manifest.</param>
    /// <returns>The validated manifest.</returns>
    /// <exception cref="Exceptions.ExtensionException">The manifest is not valid.</exception>
    ExtensionManifest Parse(string json);
}
