namespace MTPR.Agent.Core.Knowledge;

/// <summary>
/// A file that an index reads.
/// </summary>
/// <param name="Path">The path under which the file is known to the agent.</param>
/// <param name="FullPath">The absolute path of the file on disk.</param>
internal sealed record KnowledgeFile(string Path, string FullPath);
