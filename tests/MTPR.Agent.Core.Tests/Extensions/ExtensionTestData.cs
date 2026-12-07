using System.Text.Json;
using MTPR.Agent.Core.Models.Extensions;

namespace MTPR.Agent.Core.Tests.Extensions;

internal static class ExtensionTestData
{
    public const string AssemblyName = "Sample.Extension.dll";

    public const string EntryType = "Sample.SampleExtension";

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
}
