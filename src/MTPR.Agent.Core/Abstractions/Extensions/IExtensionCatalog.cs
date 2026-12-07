using MTPR.Agent.Core.Models.Extensions;

namespace MTPR.Agent.Core.Abstractions.Extensions;

/// <summary>
/// The capabilities that the active extensions add to the agent.
/// </summary>
public interface IExtensionCatalog
{
    /// <summary>
    /// Gets the tools of the active extensions.
    /// </summary>
    IReadOnlyList<ITool> Tools { get; }

    /// <summary>
    /// Gets the names of the tools that can change files in the workspace.
    /// </summary>
    IReadOnlySet<string> WorkspaceChangingTools { get; }

    /// <summary>
    /// Collects the context that the active extensions provide for one run.
    /// </summary>
    /// <param name="request">Describes the run that asks for context.</param>
    /// <param name="cancellationToken">Token used to cancel the collection.</param>
    /// <returns>The sections within the configured limits, each with the extension that provided it.</returns>
    Task<IReadOnlyList<ExtensionContextSection>> GetContextAsync(ContextRequest request, CancellationToken cancellationToken);
}
