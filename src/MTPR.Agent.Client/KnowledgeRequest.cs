namespace MTPR.Agent.Client;

/// <summary>
/// The knowledge of a workspace: the directories of its documentation and the file of its memory.
/// </summary>
/// <param name="Directories">The directories of the documentation, which lie outside of the workspace.</param>
/// <param name="MemoryFile">The file of the memory of the workspace; none when omitted.</param>
public sealed record KnowledgeRequest(IReadOnlyList<string> Directories, string? MemoryFile = null);
