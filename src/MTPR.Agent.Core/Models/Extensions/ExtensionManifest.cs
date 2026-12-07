using System.Text.Json;

namespace MTPR.Agent.Core.Models.Extensions;

/// <summary>
/// Describes an installed extension: its identity and how its code is loaded.
/// </summary>
/// <param name="Id">Unique identifier. It is also the namespace of the tools of the extension.</param>
/// <param name="Name">Name shown to the user.</param>
/// <param name="Version">Semantic version of the extension.</param>
/// <param name="Description">What the extension adds; empty when not given.</param>
/// <param name="ApiVersion">Version of the extension API that the extension was written for.</param>
/// <param name="Assembly">Path of the entry assembly, relative to the extension directory.</param>
/// <param name="EntryType">Full name of the type that implements the extension.</param>
/// <param name="ConfigurationSchema">JSON Schema of the settings, or <see langword="null"/> when the settings are not validated.</param>
public sealed record ExtensionManifest(
    string Id,
    string Name,
    string Version,
    string Description,
    int ApiVersion,
    string Assembly,
    string EntryType,
    JsonElement? ConfigurationSchema = null)
{
    /// <summary>
    /// The name of the manifest file in an extension directory.
    /// </summary>
    public const string FileName = "extension.json";

    /// <summary>
    /// The version of the extension API that this host supports.
    /// </summary>
    public const int CurrentApiVersion = 1;
}
