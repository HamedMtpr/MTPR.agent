using MTPR.Agent.Core.Abstractions.Knowledge;
using MTPR.Agent.Core.Models.Knowledge;

namespace MTPR.Agent.Core.Tests.TestDoubles;

public sealed class StubReferenceFinder(int skippedFiles = 0, params SymbolReference[] references) : IReferenceFinder
{
    public List<string> Names { get; } = [];

    public Task<ReferenceSearchResult> FindAsync(string name, CancellationToken cancellationToken)
    {
        Names.Add(name);
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult(new ReferenceSearchResult(references, skippedFiles));
    }
}
