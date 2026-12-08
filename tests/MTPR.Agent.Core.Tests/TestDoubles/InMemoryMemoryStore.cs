using MTPR.Agent.Core.Abstractions.Knowledge;
using MTPR.Agent.Core.Models.Knowledge;

namespace MTPR.Agent.Core.Tests.TestDoubles;

public sealed class InMemoryMemoryStore(params MemoryEntry[] entries) : IMemoryStore
{
    public List<MemoryEntry> Entries { get; } = [.. entries];

    public List<CancellationToken> SaveTokens { get; } = [];

    public Exception? Failure { get; set; }

    public Task<IReadOnlyList<MemoryEntry>> ReadAsync(CancellationToken cancellationToken) =>
        Failure is null ? Task.FromResult<IReadOnlyList<MemoryEntry>>([.. Entries]) : Task.FromException<IReadOnlyList<MemoryEntry>>(Failure);

    public Task SaveAsync(MemoryEntry entry, CancellationToken cancellationToken)
    {
        SaveTokens.Add(cancellationToken);

        if (Failure is not null)
        {
            return Task.FromException(Failure);
        }

        Entries.Add(entry);

        return Task.CompletedTask;
    }
}
