using MTPR.Agent.Core.Abstractions.Coding;
using MTPR.Agent.Core.Abstractions.Repositories;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Models.Repositories;
using MTPR.Agent.Core.Reviewers;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Reviewers;

public sealed class CodeReviewerIndependentValidationTests : IntegrationTest
{
    [Fact]
    public async Task ReviewAsync_WithIndependentValidator_AddsConfidenceScores()
    {
        var gitAnalyzer = new MockGitAnalyzer { IsRepository = true, IsClean = false };
        var gitDiffAnalyzer = new MockGitDiffAnalyzer();
        var codeQualityAnalyzer = new MockCodeQualityAnalyzer();
        var coverageAnalyzer = new MockCoverageAnalyzer();
        var confidenceScorer = new ConfidenceScorer();
        var independentValidator = new IndependentReviewValidator(
            gitDiffAnalyzer,
            codeQualityAnalyzer,
            confidenceScorer);
        var reviewer = new CodeReviewer(
            gitAnalyzer,
            gitDiffAnalyzer,
            codeQualityAnalyzer,
            coverageAnalyzer,
            independentValidator);

        var session = createSessionWithChanges();
        var report = await reviewer.ReviewAsync(session, "/test", CancellationToken.None);

        Assert.NotNull(report);
        Assert.NotEmpty(report.Issues);
        Assert.All(report.Issues, issue => Assert.NotEqual(ConfidenceLevel.Medium, issue.Confidence));
    }

    [Fact]
    public async Task ReviewAsync_WithoutIndependentValidator_UsesDefaultConfidence()
    {
        var gitAnalyzer = new MockGitAnalyzer { IsRepository = true, IsClean = false };
        var gitDiffAnalyzer = new MockGitDiffAnalyzer();
        var codeQualityAnalyzer = new MockCodeQualityAnalyzer();
        var coverageAnalyzer = new MockCoverageAnalyzer();
        var reviewer = new CodeReviewer(
            gitAnalyzer,
            gitDiffAnalyzer,
            codeQualityAnalyzer,
            coverageAnalyzer,
            independentValidator: null);

        var session = createSessionWithChanges();
        var report = await reviewer.ReviewAsync(session, "/test", CancellationToken.None);

        Assert.NotNull(report);
        Assert.NotEmpty(report.Issues);
        Assert.All(report.Issues, issue => Assert.Equal(ConfidenceLevel.Medium, issue.Confidence));
    }

    [Fact]
    public async Task ReviewAsync_WithSecondPass_DoesNotClaimIndependentConfirmation()
    {
        var gitAnalyzer = new MockGitAnalyzer { IsRepository = true, IsClean = false };
        var gitDiffAnalyzer = new MockGitDiffAnalyzer();
        var codeQualityAnalyzer = new MockCodeQualityAnalyzer();
        var coverageAnalyzer = new MockCoverageAnalyzer();
        var confidenceScorer = new ConfidenceScorer();
        var independentValidator = new IndependentReviewValidator(
            gitDiffAnalyzer,
            codeQualityAnalyzer,
            confidenceScorer);
        var reviewer = new CodeReviewer(
            gitAnalyzer,
            gitDiffAnalyzer,
            codeQualityAnalyzer,
            coverageAnalyzer,
            independentValidator);

        var session = createSessionWithProductionChangesOnly();
        var report = await reviewer.ReviewAsync(session, "/test", CancellationToken.None);

        Assert.NotNull(report);
        var testCoverageIssues = report.Issues
            .Where(i => i.Category == ReviewCategory.TestCoverage)
            .ToList();
        Assert.NotEmpty(testCoverageIssues);
        Assert.All(testCoverageIssues, issue => Assert.Equal(ConfidenceLevel.Low, issue.Confidence));
    }

    [Fact]
    public async Task ReviewAsync_WithIndependentValidator_DetectsLowConfidenceIssues()
    {
        var gitAnalyzer = new MockGitAnalyzer { IsRepository = true, IsClean = true };
        var gitDiffAnalyzer = new MockGitDiffAnalyzer();
        var codeQualityAnalyzer = new MockCodeQualityAnalyzer();
        var coverageAnalyzer = new MockCoverageAnalyzer();
        var confidenceScorer = new ConfidenceScorer();
        var independentValidator = new IndependentReviewValidator(
            gitDiffAnalyzer,
            codeQualityAnalyzer,
            confidenceScorer);
        var reviewer = new CodeReviewer(
            gitAnalyzer,
            gitDiffAnalyzer,
            codeQualityAnalyzer,
            coverageAnalyzer,
            independentValidator);

        var session = new CodingSession();
        session.RecordTests(true, 1);
        var report = await reviewer.ReviewAsync(session, "/test", CancellationToken.None);

        Assert.NotNull(report);
        Assert.Contains(report.Issues, i => i.Confidence == ConfidenceLevel.Low);
    }

    private static CodingSession createSessionWithChanges()
    {
        var session = new CodingSession();
        session.RecordTests(true, 5);
        session.RecordChange("src/ProductionFile.cs");
        session.RecordChange("tests/TestFile.cs");
        return session;
    }

    private static CodingSession createSessionWithProductionChangesOnly()
    {
        var session = new CodingSession();
        session.RecordTests(true, 10);
        session.RecordChange("src/ProductionFile.cs");
        return session;
    }

    private sealed class MockGitAnalyzer : IGitAnalyzer
    {
        public bool IsRepository { get; set; }
        public bool IsClean { get; set; }

        public Task<GitInfo> AnalyzeAsync(string workspaceRoot, CancellationToken cancellationToken)
        {
            return Task.FromResult(new GitInfo(IsRepository, "main", IsClean, Array.Empty<string>()));
        }
    }

    private sealed class MockGitDiffAnalyzer : IGitDiffAnalyzer
    {
        public Task<IReadOnlyList<FileDiff>> AnalyzeDiffAsync(
            string workspaceRoot,
            string? commitRange,
            CancellationToken cancellationToken)
        {
            return Task.FromResult<IReadOnlyList<FileDiff>>(Array.Empty<FileDiff>());
        }
    }

    private sealed class MockCodeQualityAnalyzer : ICodeQualityAnalyzer
    {
        public Task<IReadOnlyList<CodeQualityIssue>> AnalyzeAsync(
            string workspaceRoot,
            IReadOnlyList<string> filePaths,
            CancellationToken cancellationToken)
        {
            return Task.FromResult<IReadOnlyList<CodeQualityIssue>>(Array.Empty<CodeQualityIssue>());
        }
    }

    private sealed class MockCoverageAnalyzer : ICoverageAnalyzer
    {
        public Task<CoverageInfo?> AnalyzeAsync(
            string reportPath,
            CancellationToken cancellationToken)
        {
            return Task.FromResult<CoverageInfo?>(null);
        }
    }
}
