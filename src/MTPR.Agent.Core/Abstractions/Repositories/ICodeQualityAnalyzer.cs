using MTPR.Agent.Core.Models.Repositories;

namespace MTPR.Agent.Core.Abstractions.Repositories;

/// <summary>
/// Analyzes C# source code to detect code quality issues.
/// </summary>
public interface ICodeQualityAnalyzer
{
    /// <summary>
    /// Analyzes C# source files for code quality issues.
    /// </summary>
    /// <param name="root">The absolute repository root.</param>
    /// <param name="files">The C# file paths relative to the root.</param>
    /// <param name="cancellationToken">Token used to cancel the analysis.</param>
    /// <returns>A list of code quality issues found in the files.</returns>
    Task<IReadOnlyList<CodeQualityIssue>> AnalyzeAsync(
        string root,
        IReadOnlyList<string> files,
        CancellationToken cancellationToken);
}
