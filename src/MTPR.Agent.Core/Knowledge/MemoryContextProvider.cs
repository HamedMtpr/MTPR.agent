using MTPR.Agent.Core.Abstractions.Extensions;
using MTPR.Agent.Core.Abstractions.Knowledge;
using MTPR.Agent.Core.Formatters;
using MTPR.Agent.Core.Models.Extensions;

namespace MTPR.Agent.Core.Knowledge;

/// <summary>
/// Adds what the agent remembers to the instructions of a run: the entries that match the task best, and the latest entries.
/// </summary>
internal sealed class MemoryContextProvider(IMemoryStore store) : IContextProvider
{
    private const string title = "Memory";
    private const int maxRelevantEntries = 5;
    private const int maxRecentEntries = 3;

    /// <inheritdoc />
    public async Task<IReadOnlyList<ContextSection>> GetContextAsync(ContextRequest request, CancellationToken cancellationToken)
    {
        var entries = await store.ReadAsync(cancellationToken);
        var relevant = MemorySearch.Rank(entries, request.TaskDescription, maxRelevantEntries);
        var recent = entries.OrderByDescending(entry => entry.CreatedAt).Take(maxRecentEntries);

        return [new(title, MemoryFormatter.Format(relevant.Concat(recent).Distinct()))];
    }
}
