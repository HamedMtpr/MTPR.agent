using MTPR.Agent.Core.Models.Knowledge;

namespace MTPR.Agent.Core.Knowledge;

/// <summary>
/// Finds the remembered entries that match a question best.
/// </summary>
internal static class MemorySearch
{
    /// <returns>The entries that contain at least one word of the question, the most relevant first.</returns>
    public static IReadOnlyList<MemoryEntry> Rank(IReadOnlyList<MemoryEntry> entries, string question, int limit) =>
        RelevanceRanker.Rank(entries, textOf, question, limit);

    // The title counts twice: it says what an entry is about.
    private static string textOf(MemoryEntry entry) => $"{entry.Title} {entry.Title} {entry.Content}";
}
