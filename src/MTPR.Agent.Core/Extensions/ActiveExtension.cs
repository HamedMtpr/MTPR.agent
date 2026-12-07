using MTPR.Agent.Core.Abstractions.Extensions;
using MTPR.Agent.Core.Models.Extensions;
using MTPR.Agent.Core.Tools;

namespace MTPR.Agent.Core.Extensions;

/// <summary>
/// An extension that was started, together with the contributions that the host accepted from it.
/// </summary>
/// <param name="Manifest">The manifest of the extension.</param>
/// <param name="Loaded">The loaded code of the extension.</param>
/// <param name="Tools">The guarded tools of the extension.</param>
/// <param name="WorkspaceChangingTools">Names of the tools that can change workspace files.</param>
/// <param name="ContextProviders">The context providers of the extension.</param>
/// <param name="StatusIndex">Position of the extension in the list of statuses.</param>
internal sealed record ActiveExtension(
    ExtensionManifest Manifest,
    ILoadedExtension Loaded,
    IReadOnlyList<ExtensionTool> Tools,
    IReadOnlyList<string> WorkspaceChangingTools,
    IReadOnlyList<IContextProvider> ContextProviders,
    int StatusIndex);
