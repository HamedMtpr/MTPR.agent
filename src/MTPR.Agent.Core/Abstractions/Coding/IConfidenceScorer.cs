using MTPR.Agent.Core.Models.Coding;

namespace MTPR.Agent.Core.Abstractions.Coding;

/// <summary>
/// Calculates confidence scores for review issues based on evidence strength.
/// </summary>
public interface IConfidenceScorer
{
    /// <summary>
    /// Scores the confidence of a review issue based on available evidence.
    /// </summary>
    /// <param name="issue">The issue to score.</param>
    /// <param name="evidence">Supporting evidence for the issue.</param>
    /// <returns>Confidence level for this issue.</returns>
    ConfidenceLevel ScoreIssue(ReviewIssue issue, ReviewEvidence evidence);
}
