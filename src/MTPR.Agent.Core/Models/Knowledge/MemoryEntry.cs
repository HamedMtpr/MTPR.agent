namespace MTPR.Agent.Core.Models.Knowledge;

/// <summary>
/// One thing that the agent remembers across runs.
/// </summary>
/// <param name="Kind">Where the entry comes from.</param>
/// <param name="Title">Short heading on a single line. A note is identified by its title.</param>
/// <param name="Content">The text to remember.</param>
/// <param name="CreatedAt">When the entry was stored.</param>
public sealed record MemoryEntry(MemoryKind Kind, string Title, string Content, DateTimeOffset CreatedAt);
