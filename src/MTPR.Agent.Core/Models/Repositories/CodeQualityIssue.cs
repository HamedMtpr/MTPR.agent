namespace MTPR.Agent.Core.Models.Repositories;

/// <summary>
/// Represents a code quality issue detected during analysis.
/// </summary>
/// <param name="FilePath">The file where the issue was found.</param>
/// <param name="LineNumber">The line number where the issue occurs.</param>
/// <param name="Severity">The severity of the issue.</param>
/// <param name="Category">The category of the issue.</param>
/// <param name="Description">A description of the issue.</param>
public sealed record CodeQualityIssue(
    string FilePath,
    int LineNumber,
    CodeQualitySeverity Severity,
    string Category,
    string Description);
