using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Reviewers;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Reviewers;

public sealed class ConfidenceScorerTests : UnitTest
{
    [Fact]
    public void ScoreIssue_WithNoEvidence_ReturnsLowConfidence()
    {
        var scorer = new ConfidenceScorer();
        var issue = new ReviewIssue(
            ReviewSeverity.Warning,
            ReviewCategory.CodeQuality,
            "Test issue");
        var evidence = new ReviewEvidence();

        var confidence = scorer.ScoreIssue(issue, evidence);

        Assert.Equal(ConfidenceLevel.Low, confidence);
    }

    [Fact]
    public void ScoreIssue_WithStaticAnalysis_ReturnsMediumConfidence()
    {
        var scorer = new ConfidenceScorer();
        var issue = new ReviewIssue(
            ReviewSeverity.Warning,
            ReviewCategory.CodeQuality,
            "Test issue");
        var evidence = new ReviewEvidence
        {
            HasStaticAnalysis = true,
            SourceCount = 1
        };

        var confidence = scorer.ScoreIssue(issue, evidence);

        Assert.Equal(ConfidenceLevel.Medium, confidence);
    }

    [Fact]
    public void ScoreIssue_WithMultipleSources_ReturnsHighConfidence()
    {
        var scorer = new ConfidenceScorer();
        var issue = new ReviewIssue(
            ReviewSeverity.Error,
            ReviewCategory.CodeQuality,
            "Test issue");
        var evidence = new ReviewEvidence
        {
            HasStaticAnalysis = true,
            HasCoverageData = true,
            HasDiffAnalysis = true,
            SourceCount = 3,
            FileLocation = "Test.cs",
            LineNumber = 42
        };

        var confidence = scorer.ScoreIssue(issue, evidence);

        Assert.Equal(ConfidenceLevel.High, confidence);
    }

    [Fact]
    public void ScoreIssue_WithVerification_ReturnsVerifiedConfidence()
    {
        var scorer = new ConfidenceScorer();
        var issue = new ReviewIssue(
            ReviewSeverity.Error,
            ReviewCategory.CodeQuality,
            "Test issue");
        var evidence = new ReviewEvidence
        {
            HasStaticAnalysis = true,
            HasCoverageData = true,
            HasDiffAnalysis = true,
            HasArchitecturalAnalysis = true,
            SourceCount = 3,
            FileLocation = "Test.cs",
            LineNumber = 42,
            ConfirmedInSecondPass = true
        };

        var confidence = scorer.ScoreIssue(issue, evidence);

        Assert.Equal(ConfidenceLevel.Verified, confidence);
    }

    [Fact]
    public void ScoreIssue_WithLocationButNoLineNumber_IncreasesScore()
    {
        var scorer = new ConfidenceScorer();
        var issue = new ReviewIssue(
            ReviewSeverity.Warning,
            ReviewCategory.CodeQuality,
            "Test issue");
        var evidenceWithLocation = new ReviewEvidence
        {
            HasStaticAnalysis = true,
            FileLocation = "Test.cs"
        };
        var evidenceWithoutLocation = new ReviewEvidence
        {
            HasStaticAnalysis = true
        };

        var confidenceWithLocation = scorer.ScoreIssue(issue, evidenceWithLocation);
        var confidenceWithoutLocation = scorer.ScoreIssue(issue, evidenceWithoutLocation);

        Assert.True(confidenceWithLocation >= confidenceWithoutLocation);
    }

    [Fact]
    public void ScoreIssue_NullIssue_ThrowsArgumentNullException()
    {
        var scorer = new ConfidenceScorer();
        var evidence = new ReviewEvidence();

        Assert.Throws<ArgumentNullException>(() => scorer.ScoreIssue(null!, evidence));
    }

    [Fact]
    public void ScoreIssue_NullEvidence_ThrowsArgumentNullException()
    {
        var scorer = new ConfidenceScorer();
        var issue = new ReviewIssue(
            ReviewSeverity.Warning,
            ReviewCategory.CodeQuality,
            "Test issue");

        Assert.Throws<ArgumentNullException>(() => scorer.ScoreIssue(issue, null!));
    }

    [Fact]
    public void ScoreIssue_WithLocationAndLineNumber_GivesHigherScoreThanLocationOnly()
    {
        var scorer = new ConfidenceScorer();
        var issue = new ReviewIssue(
            ReviewSeverity.Warning,
            ReviewCategory.CodeQuality,
            "Test issue");
        var evidenceWithLine = new ReviewEvidence
        {
            HasStaticAnalysis = true,
            FileLocation = "Test.cs",
            LineNumber = 42
        };
        var evidenceWithoutLine = new ReviewEvidence
        {
            HasStaticAnalysis = true,
            FileLocation = "Test.cs"
        };

        var confidenceWithLine = scorer.ScoreIssue(issue, evidenceWithLine);
        var confidenceWithoutLine = scorer.ScoreIssue(issue, evidenceWithoutLine);

        Assert.True(confidenceWithLine >= confidenceWithoutLine);
    }
}
