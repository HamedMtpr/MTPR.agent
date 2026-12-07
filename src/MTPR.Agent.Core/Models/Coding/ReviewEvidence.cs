namespace MTPR.Agent.Core.Models.Coding;

/// <summary>
/// Evidence supporting a review issue detection.
/// </summary>
public sealed record ReviewEvidence
{
    /// <summary>
    /// Number of independent sources that detected this issue.
    /// </summary>
    public int SourceCount { get; init; }

    /// <summary>
    /// Whether the issue was detected through static analysis.
    /// </summary>
    public bool HasStaticAnalysis { get; init; }

    /// <summary>
    /// Whether the issue was detected through coverage analysis.
    /// </summary>
    public bool HasCoverageData { get; init; }

    /// <summary>
    /// Coverage report that produced the finding, without implying it belongs to the current test run.
    /// </summary>
    public string? CoverageReportPath { get; init; }

    /// <summary>
    /// Whether the issue was detected through diff analysis.
    /// </summary>
    public bool HasDiffAnalysis { get; init; }

    /// <summary>
    /// Whether the issue was detected through architectural analysis.
    /// </summary>
    public bool HasArchitecturalAnalysis { get; init; }

    /// <summary>
    /// Whether the issue was confirmed in a second pass.
    /// </summary>
    public bool ConfirmedInSecondPass { get; init; }

    /// <summary>
    /// Specific file location if available.
    /// </summary>
    public string? FileLocation { get; init; }

    /// <summary>
    /// Line number if available.
    /// </summary>
    public int? LineNumber { get; init; }
}
