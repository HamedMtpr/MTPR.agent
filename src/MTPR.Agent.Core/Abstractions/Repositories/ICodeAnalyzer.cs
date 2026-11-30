using MTPR.Agent.Core.Models.Repositories;

namespace MTPR.Agent.Core.Abstractions.Repositories;

/// <summary>
/// Extracts declarations from C# source files.
/// </summary>
public interface ICodeAnalyzer
{
    /// <summary>
    /// Parses C# files and lists the types they declare.
    /// </summary>
    /// <param name="root">The absolute repository root.</param>
    /// <param name="files">The C# file paths relative to the root.</param>
    /// <param name="cancellationToken">Token used to cancel the analysis.</param>
    /// <returns>One summary per file.</returns>
    Task<IReadOnlyList<SourceFileSummary>> AnalyzeAsync(
        string root,
        IReadOnlyList<string> files,
        CancellationToken cancellationToken);
}
