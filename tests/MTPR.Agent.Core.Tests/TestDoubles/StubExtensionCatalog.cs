using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Extensions;
using MTPR.Agent.Core.Models.Extensions;

namespace MTPR.Agent.Core.Tests.TestDoubles;

public sealed class StubExtensionCatalog(
    IReadOnlyList<ITool>? tools = null,
    IReadOnlyList<string>? workspaceChangingTools = null,
    IReadOnlyList<ExtensionContextSection>? sections = null) : IExtensionCatalog
{
    public IReadOnlyList<ITool> Tools { get; } = tools ?? [];

    public IReadOnlySet<string> WorkspaceChangingTools { get; } = new HashSet<string>(workspaceChangingTools ?? []);

    public List<ContextRequest> Requests { get; } = [];

    public Task<IReadOnlyList<ExtensionContextSection>> GetContextAsync(ContextRequest request, CancellationToken cancellationToken)
    {
        Requests.Add(request);
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult(sections ?? []);
    }
}
