using MTPR.Agent.Core.Models.Knowledge;

namespace MTPR.Agent.Core.Knowledge;

/// <summary>
/// The content of the memory file.
/// </summary>
/// <param name="Version">The version of the file format.</param>
/// <param name="Entries">The remembered entries, the oldest first.</param>
internal sealed record MemoryDocument(int Version, IReadOnlyList<MemoryEntry> Entries);
