using System.Reflection;
using System.Runtime.Loader;
using MTPR.Agent.Core.Abstractions.Extensions;

namespace MTPR.Agent.Core.Extensions;

/// <summary>
/// Holds the assemblies of one extension apart from the host and from the other extensions.
/// An assembly that lies next to the entry assembly belongs to the extension, so two extensions can use different versions of one library.
/// Every other assembly comes from the host. The assembly that defines the extension API always comes from the host, so both sides agree on its types.
/// Assemblies are read into memory, so the files of an installed extension are never locked.
/// </summary>
internal sealed class ExtensionLoadContext(string extensionId, string assemblyPath)
    : AssemblyLoadContext($"extension:{extensionId}", isCollectible: true)
{
    private static readonly string hostAssemblyName = typeof(IAgentExtension).Assembly.GetName().Name!;

    private readonly string directory = Path.GetDirectoryName(assemblyPath)!;

    public Assembly LoadEntryAssembly() => loadFromFile(assemblyPath);

    protected override Assembly? Load(AssemblyName assemblyName)
    {
        if (string.Equals(assemblyName.Name, hostAssemblyName, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var path = Path.Combine(directory, $"{assemblyName.Name}.dll");

        return File.Exists(path) ? loadFromFile(path) : null;
    }

    private Assembly loadFromFile(string path)
    {
        using var assembly = File.OpenRead(path);
        var symbolsPath = Path.ChangeExtension(path, ".pdb");

        if (!File.Exists(symbolsPath))
        {
            return LoadFromStream(assembly);
        }

        using var symbols = File.OpenRead(symbolsPath);

        return LoadFromStream(assembly, symbols);
    }
}
