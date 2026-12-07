namespace MTPR.Agent.Core.Abstractions.Extensions;

/// <summary>
/// An extension whose code is loaded. Disposing it releases the code.
/// </summary>
public interface ILoadedExtension : IDisposable
{
    /// <summary>
    /// Gets the entry object of the extension.
    /// </summary>
    IAgentExtension Extension { get; }
}
