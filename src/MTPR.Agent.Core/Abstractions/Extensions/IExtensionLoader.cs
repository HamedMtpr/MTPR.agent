using MTPR.Agent.Core.Models.Extensions;

namespace MTPR.Agent.Core.Abstractions.Extensions;

/// <summary>
/// Creates the entry object of a discovered extension.
/// </summary>
public interface IExtensionLoader
{
    /// <summary>
    /// Loads the code of an extension and creates its entry object.
    /// </summary>
    /// <param name="extension">The extension to load.</param>
    /// <returns>The loaded extension. Disposing it releases the code.</returns>
    /// <exception cref="Exceptions.ExtensionException">The extension cannot be loaded.</exception>
    ILoadedExtension Load(DiscoveredExtension extension);
}
