using MTPR.Agent.Core.Abstractions.Extensions;

namespace MTPR.Agent.Core.Extensions;

/// <summary>
/// An extension that was loaded from an assembly. Disposing it starts the unloading of its assemblies,
/// which completes when nothing refers to the objects of the extension any more.
/// </summary>
internal sealed class LoadedAssemblyExtension(ExtensionLoadContext context, IAgentExtension extension) : ILoadedExtension
{
    public IAgentExtension Extension { get; } = extension;

    public void Dispose() => context.Unload();
}
