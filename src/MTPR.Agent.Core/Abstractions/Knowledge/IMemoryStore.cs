using MTPR.Agent.Core.Models.Knowledge;

namespace MTPR.Agent.Core.Abstractions.Knowledge;

/// <summary>
/// Keeps what the agent remembers across runs.
/// </summary>
public interface IMemoryStore
{
    /// <summary>
    /// Reads every remembered entry.
    /// </summary>
    /// <param name="cancellationToken">Token used to cancel the call.</param>
    /// <returns>The entries, the oldest first.</returns>
    Task<IReadOnlyList<MemoryEntry>> ReadAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Stores an entry. A note replaces the note with the same title; the outcome of a run is always added.
    /// </summary>
    /// <param name="entry">The entry to store.</param>
    /// <param name="cancellationToken">Token used to cancel the call.</param>
    /// <returns>A task that completes when the entry is stored.</returns>
    Task SaveAsync(MemoryEntry entry, CancellationToken cancellationToken);
}
