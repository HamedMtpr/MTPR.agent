namespace MTPR.Agent.Core.Models.Extensions;

/// <summary>
/// The observable state of one extension.
/// </summary>
/// <param name="Id">Identifier of the extension, or the name of its directory when the manifest was rejected.</param>
/// <param name="Version">Version of the extension; empty when the manifest was rejected.</param>
/// <param name="Directory">The absolute directory of the extension.</param>
/// <param name="State">Where the extension is in its lifecycle.</param>
/// <param name="Detail">Explains the state, for example the reason of a failure.</param>
/// <param name="Tools">Names of the tools that the extension contributed.</param>
public sealed record ExtensionStatus(
    string Id,
    string Version,
    string Directory,
    ExtensionState State,
    string Detail,
    IReadOnlyList<string> Tools);
