using MTPR.Agent.Core.Models.Repositories;

namespace MTPR.Agent.Core.Abstractions.Repositories;

/// <summary>
/// Summarizes the shape of a file tree.
/// </summary>
public interface ISourceTreeAnalyzer
{
    /// <summary>
    /// Counts files by extension and by top-level directory.
    /// </summary>
    /// <param name="files">The repository-relative file paths.</param>
    /// <returns>The summary.</returns>
    SourceTreeInfo Analyze(IReadOnlyList<string> files);
}
