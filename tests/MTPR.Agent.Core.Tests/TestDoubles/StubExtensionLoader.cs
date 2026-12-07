using MTPR.Agent.Core.Abstractions.Extensions;
using MTPR.Agent.Core.Models.Extensions;

namespace MTPR.Agent.Core.Tests.TestDoubles;

public sealed class StubExtensionLoader : IExtensionLoader
{
    private readonly Dictionary<string, Func<ILoadedExtension>> loads = new(StringComparer.Ordinal);

    public List<string> LoadedIds { get; } = [];

    public StubExtensionLoader Add(string id, ILoadedExtension loaded) => Add(id, () => loaded);

    public StubExtensionLoader Add(string id, Func<ILoadedExtension> load)
    {
        loads.Add(id, load);

        return this;
    }

    public ILoadedExtension Load(DiscoveredExtension extension)
    {
        LoadedIds.Add(extension.Manifest.Id);

        return loads[extension.Manifest.Id]();
    }
}
