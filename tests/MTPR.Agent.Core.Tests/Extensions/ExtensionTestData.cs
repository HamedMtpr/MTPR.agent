using System.Diagnostics;
using System.Text.Json;
using MTPR.Agent.Core.Models.Extensions;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Extensions;

internal static class ExtensionTestData
{
    public const string AssemblyName = "Sample.Extension.dll";

    public const string EntryType = "Sample.SampleExtension";

    private const string assemblySimpleName = "Sample.Extension";

    public static ExtensionManifest CreateManifest(
        string id,
        string assembly = AssemblyName,
        string entryType = EntryType,
        string? configurationSchema = null) =>
        new(
            id,
            $"Extension {id}",
            "1.0.0",
            string.Empty,
            ExtensionManifest.CurrentApiVersion,
            assembly,
            entryType,
            configurationSchema is null ? null : JsonTestData.Parse(configurationSchema));

    public static string CreateManifestJson(string id, string assembly = AssemblyName, string entryType = EntryType) =>
        JsonSerializer.Serialize(new
        {
            id,
            name = $"Extension {id}",
            version = "1.0.0",
            apiVersion = ExtensionManifest.CurrentApiVersion,
            assembly,
            entryType
        });

    public static string InstallManifest(string extensionsRoot, string folder, string manifestJson)
    {
        var directory = Path.Combine(extensionsRoot, folder);

        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, ExtensionManifest.FileName), manifestJson);

        return directory;
    }

    /// <summary>
    /// Compiles an extension and installs it with its manifest, and with the library it brings along when a version is given.
    /// </summary>
    public static DiscoveredExtension InstallExtension(
        string extensionsRoot,
        string id,
        string source,
        bool emitSymbols = false,
        string? libraryVersion = null)
    {
        var directory = InstallManifest(extensionsRoot, id, CreateManifestJson(id));
        CompiledAssembly[] libraries = libraryVersion is null
            ? []
            : [ExtensionCompiler.Compile("Shared.Library", ExtensionSources.Library(libraryVersion))];

        foreach (var library in libraries)
        {
            library.WriteTo(directory);
        }

        ExtensionCompiler.Compile(assemblySimpleName, source, emitSymbols, libraries).WriteTo(directory);

        return new(CreateManifest(id), directory);
    }

    /// <summary>
    /// Waits until the garbage collector released an object, and returns whether it did.
    /// Unloading completes when the last reference to the code is gone. Another thread may still be returning
    /// from the call that held it, so the collection is repeated for a while instead of a fixed number of times.
    /// </summary>
    public static bool WaitUntilCollected(WeakReference reference)
    {
        var waited = Stopwatch.StartNew();

        while (reference.IsAlive && waited.Elapsed < TimeSpan.FromSeconds(30))
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            Thread.Sleep(10);
        }

        return !reference.IsAlive;
    }
}
