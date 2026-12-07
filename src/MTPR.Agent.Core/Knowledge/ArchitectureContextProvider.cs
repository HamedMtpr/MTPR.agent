using MTPR.Agent.Core.Abstractions.Extensions;
using MTPR.Agent.Core.Abstractions.Knowledge;
using MTPR.Agent.Core.Formatters;
using MTPR.Agent.Core.Models.Extensions;

namespace MTPR.Agent.Core.Knowledge;

/// <summary>
/// Adds the structure of the workspace to the instructions of a run, so that the agent starts with an overview.
/// The namespaces of test code and the imports of the namespaces are left to the tool that describes the architecture.
/// </summary>
internal sealed class ArchitectureContextProvider(IArchitectureAnalyzer analyzer) : IContextProvider
{
    private const string title = "Architecture";

    /// <inheritdoc />
    public async Task<IReadOnlyList<ContextSection>> GetContextAsync(ContextRequest request, CancellationToken cancellationToken) =>
        [new(title, ArchitectureFormatter.Format(await analyzer.AnalyzeAsync(cancellationToken), detailed: false))];
}
