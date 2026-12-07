using MTPR.Agent.Core.Abstractions.Knowledge;
using MTPR.Agent.Core.Models.Knowledge;

namespace MTPR.Agent.Core.Tests.TestDoubles;

public sealed class StubSymbolIndex(SymbolIndexSnapshot snapshot) : ISymbolIndex
{
    public StubSymbolIndex(params SourceFileSymbols[] files)
        : this(new SymbolIndexSnapshot(files, 0))
    {
    }

    public int Calls { get; private set; }

    public Task<SymbolIndexSnapshot> GetSnapshotAsync(CancellationToken cancellationToken)
    {
        Calls++;
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult(snapshot);
    }
}
