using MTPR.Agent.Core.Abstractions.Coding;
using MTPR.Agent.Core.Models.Coding;

namespace MTPR.Agent.Core.Reviewers;

/// <summary>
/// Calculates confidence scores for review issues based on evidence strength and multiple detection sources.
/// </summary>
public sealed class ConfidenceScorer : IConfidenceScorer
{
    /// <inheritdoc />
    public ConfidenceLevel ScoreIssue(ReviewIssue issue, ReviewEvidence evidence)
    {
        ArgumentNullException.ThrowIfNull(issue);
        ArgumentNullException.ThrowIfNull(evidence);

        var score = calculateBaseScore(evidence);
        score += calculateLocationScore(evidence);
        score += calculateMultiSourceScore(evidence);
        score += calculateVerificationScore(evidence);

        return mapScoreToConfidence(score);
    }

    private static int calculateBaseScore(ReviewEvidence evidence)
    {
        var score = 0;

        if (evidence.HasStaticAnalysis)
        {
            score += 2;
        }

        if (evidence.HasCoverageData)
        {
            score += 2;
        }

        if (evidence.HasDiffAnalysis)
        {
            score += 1;
        }

        if (evidence.HasArchitecturalAnalysis)
        {
            score += 1;
        }

        return score;
    }

    private static int calculateLocationScore(ReviewEvidence evidence)
    {
        if (!string.IsNullOrEmpty(evidence.FileLocation))
        {
            return evidence.LineNumber.HasValue ? 2 : 1;
        }

        return 0;
    }

    private static int calculateMultiSourceScore(ReviewEvidence evidence)
    {
        return evidence.SourceCount switch
        {
            >= 3 => 3,
            2 => 2,
            1 => 0,
            _ => 0
        };
    }

    private static int calculateVerificationScore(ReviewEvidence evidence)
    {
        return evidence.ConfirmedInSecondPass ? 2 : 0;
    }

    private static ConfidenceLevel mapScoreToConfidence(int score)
    {
        return score switch
        {
            >= 9 => ConfidenceLevel.Verified,
            >= 6 => ConfidenceLevel.High,
            >= 3 => ConfidenceLevel.Medium,
            _ => ConfidenceLevel.Low
        };
    }
}
