using MTPR.Agent.Core.Models.Repositories;

namespace MTPR.Agent.Core.Abstractions.Repositories;

/// <summary>
/// Parses test coverage reports to extract coverage metrics.
/// </summary>
public interface ICoverageAnalyzer
{
    /// <summary>
    /// Parses a Cobertura XML coverage report.
    /// </summary>
    /// <param name="reportPath">The absolute path to the coverage report file.</param>
    /// <param name="cancellationToken">Token used to cancel the analysis.</param>
    /// <returns>Coverage information extracted from the report.</returns>
    Task<CoverageInfo?> AnalyzeAsync(string reportPath, CancellationToken cancellationToken);
}
