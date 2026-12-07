using MTPR.Agent.Core.Abstractions.Knowledge;
using MTPR.Agent.Core.Models.Knowledge;

namespace MTPR.Agent.Core.Tests.TestDoubles;

public sealed class StubDependencyGraphAnalyzer(DependencyGraph graph) : IDependencyGraphAnalyzer
{
    public Task<DependencyGraph> AnalyzeAsync(CancellationToken cancellationToken) => Task.FromResult(graph);
}
