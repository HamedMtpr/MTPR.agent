namespace MTPR.Agent.Core.Models.Coding;

/// <summary>
/// One issue discovered during code review.
/// </summary>
/// <param name="Severity">How critical the issue is.</param>
/// <param name="Category">What aspect of code quality the issue affects.</param>
/// <param name="Description">What the issue is.</param>
/// <param name="Location">Where the issue was found; empty when not specific to a file.</param>
/// <param name="Confidence">Confidence level in this detection.</param>
/// <param name="Evidence">Analysis evidence supporting the finding, when available.</param>
public sealed record ReviewIssue(
    ReviewSeverity Severity,
    ReviewCategory Category,
    string Description,
    string Location = "",
    ConfidenceLevel Confidence = ConfidenceLevel.Medium,
    ReviewEvidence? Evidence = null);
