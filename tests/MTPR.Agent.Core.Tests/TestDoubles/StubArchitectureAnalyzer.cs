using MTPR.Agent.Core.Abstractions.Knowledge;
using MTPR.Agent.Core.Models.Knowledge;

namespace MTPR.Agent.Core.Tests.TestDoubles;

public sealed class StubArchitectureAnalyzer(ArchitectureOverview overview) : IArchitectureAnalyzer
{
    public Task<ArchitectureOverview> AnalyzeAsync(CancellationToken cancellationToken) => Task.FromResult(overview);
}
