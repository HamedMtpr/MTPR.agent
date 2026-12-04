using MTPR.Agent.Core.Abstractions.Coding;
using MTPR.Agent.Core.Abstractions.Repositories;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Models.Repositories;
using MTPR.Agent.Core.Reviewers;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Reviewers;

public sealed class IndependentReviewValidatorTests : UnitTest
{
    [Fact]
    public async Task ValidateAsync_WithNoIssues_ReturnsEmptyList()
    {
        var validator = createValidator();
        var session = createSession();
        var issues = new List<ReviewIssue>();

        var result = await validator.ValidateAsync(issues, session, "/test", CancellationToken.None);

        Assert.Empty(result);
    }

    [Fact]
    public async Task ValidateAsync_WithSingleIssue_AddsConfidenceScore()
    {
        var validator = createValidator();
        var session = createSession();
        var issues = new List<ReviewIssue>
        {
            new ReviewIssue(
                ReviewSeverity.Warning,
                ReviewCategory.CodeQuality,
                "Test issue")
        };

        var result = await validator.ValidateAsync(issues, session, "/test", CancellationToken.None);

        Assert.Single(result);
        Assert.NotEqual(ConfidenceLevel.Medium, result[0].Confidence);
    }

    [Fact]
    public async Task ValidateAsync_WithRepeatedHeuristic_DoesNotIncreaseConfidence()
    {
        var gitDiffAnalyzer = new MockGitDiffAnalyzer();
        var codeQualityAnalyzer = new MockCodeQualityAnalyzer();
        var confidenceScorer = new ConfidenceScorer();
        var validator = new IndependentReviewValidator(
            gitDiffAnalyzer,
            codeQualityAnalyzer,
            confidenceScorer);

        var session = createSessionWithProductionChangesOnly();
        var issues = new List<ReviewIssue>
        {
            new ReviewIssue(
                ReviewSeverity.Warning,
                ReviewCategory.TestCoverage,
                "Production code was changed but no test files were modified.",
                string.Empty,
                ConfidenceLevel.Low)
        };

        var result = await validator.ValidateAsync(issues, session, "/test", CancellationToken.None);

        Assert.Single(result);
        Assert.Equal(ConfidenceLevel.Low, result[0].Confidence);
    }

    [Theory]
    [InlineData("Production code was changed")]
    [InlineData("Production code was changed but no test files were modified. Additional details.")]
    public async Task ValidateAsync_WhenDescriptionsContainOneAnother_DoesNotConfirmIssue(string description)
    {
        var issues = new List<ReviewIssue>
        {
            new(ReviewSeverity.Warning, ReviewCategory.TestCoverage, description)
        };

        var result = await createValidator().ValidateAsync(
            issues, createSessionWithProductionChangesOnly(), "/test", CancellationToken.None);

        Assert.Equal(2, result.Count);
        Assert.Equal(description, result[0].Description);
        Assert.Equal(ConfidenceLevel.Low, result[0].Confidence);
    }

    [Fact]
    public async Task ValidateAsync_WhenIssueIsAddedDuringAnalysis_UsesEmptyEvidence()
    {
        var issues = new List<ReviewIssue>();
        var addedIssue = new ReviewIssue(ReviewSeverity.Info, ReviewCategory.Architecture, "Added during analysis");
        var gitDiffAnalyzer = Substitute.For<IGitDiffAnalyzer>();
        gitDiffAnalyzer.AnalyzeDiffAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                if (issues.Count == 0)
                {
                    issues.Add(addedIssue);
                }

                return Task.FromResult<IReadOnlyList<FileDiff>>([]);
            });
        var scorer = Substitute.For<IConfidenceScorer>();
        scorer.ScoreIssue(Arg.Any<ReviewIssue>(), Arg.Any<ReviewEvidence>()).Returns(ConfidenceLevel.Low);
        var validator = new IndependentReviewValidator(gitDiffAnalyzer, new MockCodeQualityAnalyzer(), scorer);

        var result = await validator.ValidateAsync(issues, createSession(), "/test", CancellationToken.None);

        Assert.Equal(addedIssue with { Confidence = ConfidenceLevel.Low, Evidence = new ReviewEvidence() }, Assert.Single(result));
        scorer.Received(1).ScoreIssue(addedIssue, Arg.Is<ReviewEvidence>(evidence => evidence.SourceCount == 0));
    }

    [Fact]
    public async Task ValidateAsync_NullIssues_ThrowsArgumentNullException()
    {
        var validator = createValidator();
        var session = createSession();

        await Assert.ThrowsAsync<ArgumentNullException>(
            () => validator.ValidateAsync(null!, session, "/test", CancellationToken.None));
    }

    [Fact]
    public async Task ValidateAsync_NullSession_ThrowsArgumentNullException()
    {
        var validator = createValidator();
        var issues = new List<ReviewIssue>();

        await Assert.ThrowsAsync<ArgumentNullException>(
            () => validator.ValidateAsync(issues, null!, "/test", CancellationToken.None));
    }

    [Fact]
    public async Task ValidateAsync_EmptyWorkspaceRoot_ThrowsArgumentException()
    {
        var validator = createValidator();
        var session = createSession();
        var issues = new List<ReviewIssue>();

        await Assert.ThrowsAsync<ArgumentException>(
            () => validator.ValidateAsync(issues, session, string.Empty, CancellationToken.None));
    }

    [Fact]
    public async Task ValidateAsync_WithDiffFileMatch_DoesNotClaimCorroboration()
    {
        var gitDiffAnalyzer = new MockGitDiffAnalyzer
        {
            Diffs = new List<FileDiff>
            {
                new FileDiff(
                    "src/Test.cs",
                    FileChangeType.Modified,
                    null,
                    10,
                    5,
                    Array.Empty<DiffHunk>())
            }
        };
        var codeQualityAnalyzer = new MockCodeQualityAnalyzer();
        var confidenceScorer = new ConfidenceScorer();
        var validator = new IndependentReviewValidator(
            gitDiffAnalyzer,
            codeQualityAnalyzer,
            confidenceScorer);

        var session = createSession();
        var issues = new List<ReviewIssue>
        {
            new ReviewIssue(
                ReviewSeverity.Warning,
                ReviewCategory.CodeQuality,
                "Issue in Test.cs",
                "Test.cs:10",
                ConfidenceLevel.Low)
        };

        var result = await validator.ValidateAsync(issues, session, "/test", CancellationToken.None);

        Assert.Single(result);
        Assert.Equal(ConfidenceLevel.Low, result[0].Confidence);
    }

    [Fact]
    public async Task ValidateAsync_WithCodeQualityMatch_EnhancesEvidence()
    {
        var gitDiffAnalyzer = new MockGitDiffAnalyzer();
        var codeQualityAnalyzer = new MockCodeQualityAnalyzer
        {
            Issues = new List<CodeQualityIssue>
            {
                new CodeQualityIssue(
                    "Test.cs",
                    10,
                    CodeQualitySeverity.Warning,
                    "Quality",
                    "Quality issue")
            }
        };
        var confidenceScorer = new ConfidenceScorer();
        var validator = new IndependentReviewValidator(
            gitDiffAnalyzer,
            codeQualityAnalyzer,
            confidenceScorer);

        var session = createSessionWithChanges();
        var issues = new List<ReviewIssue>
        {
            new ReviewIssue(
                ReviewSeverity.Warning,
                ReviewCategory.CodeQuality,
                "Quality issue",
                "Test.cs:10",
                ConfidenceLevel.Low)
        };

        var result = await validator.ValidateAsync(issues, session, "/test", CancellationToken.None);

        Assert.Single(result);
        Assert.True(result[0].Confidence >= ConfidenceLevel.Medium);
        Assert.True(result[0].Evidence!.HasStaticAnalysis);
        Assert.Equal(1, result[0].Evidence!.SourceCount);
        Assert.False(result[0].Evidence!.ConfirmedInSecondPass);
    }

    [Fact]
    public async Task ValidateAsync_SameLocationDifferentFinding_IsNotEvidence()
    {
        var quality = new MockCodeQualityAnalyzer
        {
            Issues = [new CodeQualityIssue("src/Example.cs", 5, CodeQualitySeverity.Warning, "Quality", "Different finding")]
        };
        var validator = new IndependentReviewValidator(new MockGitDiffAnalyzer(), quality, new ConfidenceScorer());
        var session = createSessionWithChanges();
        var issue = new ReviewIssue(ReviewSeverity.Warning, ReviewCategory.CodeQuality, "Original finding", "src/Example.cs:5");

        var result = await validator.ValidateAsync([issue], session, "/test", CancellationToken.None);

        Assert.False(result[0].Evidence!.HasStaticAnalysis);
        Assert.Equal(0, result[0].Evidence!.SourceCount);
    }

    [Fact]
    public async Task ValidateAsync_SecondPassFindsNewIssue_AddsToResults()
    {
        var validator = createValidator();
        var session = createSessionWithLowTestCount();
        var issues = new List<ReviewIssue>();

        var result = await validator.ValidateAsync(issues, session, "/test", CancellationToken.None);

        Assert.NotEmpty(result);
        Assert.Contains(result, i => i.Description.Contains("test count", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ValidateAsync_WithNonCsFiles_SkipsCodeQualityAnalysis()
    {
        var gitDiffAnalyzer = new MockGitDiffAnalyzer();
        var codeQualityAnalyzer = new MockCodeQualityAnalyzer();
        var confidenceScorer = new ConfidenceScorer();
        var validator = new IndependentReviewValidator(
            gitDiffAnalyzer,
            codeQualityAnalyzer,
            confidenceScorer);

        var session = new CodingSession();
        session.RecordChange("README.md");
        session.RecordChange("package.json");
        session.RecordTests(true, 10);

        var issues = new List<ReviewIssue>
        {
            new ReviewIssue(
                ReviewSeverity.Warning,
                ReviewCategory.CodeQuality,
                "Test issue",
                "README.md",
                ConfidenceLevel.Low)
        };

        var result = await validator.ValidateAsync(issues, session, "/test", CancellationToken.None);

        Assert.Single(result);
        Assert.Empty(codeQualityAnalyzer.AnalyzeCalls);
    }

    [Fact]
    public async Task ValidateAsync_WithCodeQualityAnalyzerFailure_ReportsFailure()
    {
        var gitDiffAnalyzer = new MockGitDiffAnalyzer();
        var codeQualityAnalyzer = new MockCodeQualityAnalyzer { ShouldThrow = true };
        var confidenceScorer = new ConfidenceScorer();
        var validator = new IndependentReviewValidator(
            gitDiffAnalyzer,
            codeQualityAnalyzer,
            confidenceScorer);

        var session = createSessionWithChanges();
        var issues = new List<ReviewIssue>
        {
            new ReviewIssue(
                ReviewSeverity.Warning,
                ReviewCategory.CodeQuality,
                "Test issue",
                "src/ProductionFile.cs",
                ConfidenceLevel.Low)
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() => validator.ValidateAsync(issues, session, "/test", CancellationToken.None));
    }

    [Fact]
    public async Task ValidateAsync_WithLargeFileAdditions_DetectsInSecondPass()
    {
        var gitDiffAnalyzer = new MockGitDiffAnalyzer
        {
            Diffs = new List<FileDiff>
            {
                new FileDiff(
                    "src/LargeFile.cs",
                    FileChangeType.Added,
                    null,
                    150,
                    0,
                    new List<DiffHunk>())
            }
        };
        var codeQualityAnalyzer = new MockCodeQualityAnalyzer();
        var confidenceScorer = new ConfidenceScorer();
        var validator = new IndependentReviewValidator(
            gitDiffAnalyzer,
            codeQualityAnalyzer,
            confidenceScorer);

        var session = createSession();
        var issues = new List<ReviewIssue>();

        var result = await validator.ValidateAsync(issues, session, "/test", CancellationToken.None);

        Assert.Contains(result, i => i.Description.Contains("Large file addition", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ValidateAsync_WithGitDiffAnalyzerFailure_ReportsFailure()
    {
        var gitDiffAnalyzer = new MockGitDiffAnalyzer { ShouldThrow = true };
        var codeQualityAnalyzer = new MockCodeQualityAnalyzer();
        var confidenceScorer = new ConfidenceScorer();
        var validator = new IndependentReviewValidator(
            gitDiffAnalyzer,
            codeQualityAnalyzer,
            confidenceScorer);

        var session = createSessionWithLowTestCount();
        var issues = new List<ReviewIssue>();

        await Assert.ThrowsAsync<InvalidOperationException>(() => validator.ValidateAsync(issues, session, "/test", CancellationToken.None));
    }

    [Fact]
    public async Task ValidateAsync_WithCancellation_ThrowsOperationCanceledException()
    {
        var validator = createValidator();
        var session = createSession();
        var issues = new List<ReviewIssue>();
        var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => validator.ValidateAsync(issues, session, "/test", cts.Token));
    }

    private static IndependentReviewValidator createValidator()
    {
        return new IndependentReviewValidator(
            new MockGitDiffAnalyzer(),
            new MockCodeQualityAnalyzer(),
            new ConfidenceScorer());
    }

    private static CodingSession createSession()
    {
        var session = new CodingSession();
        session.RecordTests(true, 10);
        return session;
    }

    private static CodingSession createSessionWithChanges()
    {
        var session = createSession();
        session.RecordChange("src/ProductionFile.cs");
        session.RecordChange("tests/ProductionFileTests.cs");
        return session;
    }

    private static CodingSession createSessionWithProductionChangesOnly()
    {
        var session = createSession();
        session.RecordChange("src/ProductionFile.cs");
        return session;
    }

    private static CodingSession createSessionWithLowTestCount()
    {
        var session = new CodingSession();
        session.RecordTests(true, 3);
        return session;
    }

    private sealed class MockGitDiffAnalyzer : IGitDiffAnalyzer
    {
        public List<FileDiff> Diffs { get; set; } = new();
        public bool ShouldThrow { get; set; }

        public Task<IReadOnlyList<FileDiff>> AnalyzeDiffAsync(
            string workspaceRoot,
            string? commitRange,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (ShouldThrow)
            {
                throw new InvalidOperationException("Git diff analyzer failure");
            }
            return Task.FromResult<IReadOnlyList<FileDiff>>(Diffs);
        }
    }

    private sealed class MockCodeQualityAnalyzer : ICodeQualityAnalyzer
    {
        public List<CodeQualityIssue> Issues { get; set; } = new();
        public bool ShouldThrow { get; set; }
        public List<(string WorkspaceRoot, IReadOnlyList<string> FilePaths)> AnalyzeCalls { get; } = new();

        public Task<IReadOnlyList<CodeQualityIssue>> AnalyzeAsync(
            string workspaceRoot,
            IReadOnlyList<string> filePaths,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            AnalyzeCalls.Add((workspaceRoot, filePaths));
            if (ShouldThrow)
            {
                throw new InvalidOperationException("Code quality analyzer failure");
            }
            return Task.FromResult<IReadOnlyList<CodeQualityIssue>>(Issues);
        }
    }

    [Fact]
    public async Task ValidateAsync_WithIssuesHavingSimilarDescriptions_MatchesCorrectly()
    {
        var validator = createValidator();
        var session = createSession();
        
        var issue1 = new ReviewIssue(
            ReviewSeverity.Warning,
            ReviewCategory.TestCoverage,
            "Production code changed without tests",
            "src/File.cs",
            ConfidenceLevel.Low);
            
        var issue2 = new ReviewIssue(
            ReviewSeverity.Warning,
            ReviewCategory.TestCoverage,
            "Test files not updated for production changes",
            "src/File.cs",
            ConfidenceLevel.Low);

        var issues = new List<ReviewIssue> { issue1, issue2 };

        var result = await validator.ValidateAsync(issues, session, "/test", CancellationToken.None);

        Assert.Equal(2, result.Count);
    }

    [Fact]
    public async Task ValidateAsync_WithLocationContainingLineAndSpace_ExtractsLineNumber()
    {
        var gitDiffAnalyzer = new MockGitDiffAnalyzer
        {
            Diffs = new List<FileDiff>
            {
                new FileDiff(
                    "src/Test.cs",
                    FileChangeType.Modified,
                    null,
                    10,
                    5,
                    new List<DiffHunk>())
            }
        };
        var codeQualityAnalyzer = new MockCodeQualityAnalyzer
        {
            Issues = new List<CodeQualityIssue>
            {
                new CodeQualityIssue(
                    "src/Test.cs",
                    42,
                    CodeQualitySeverity.Warning,
                    "Quality",
                    "Issue at line")
            }
        };
        var validator = new IndependentReviewValidator(
            gitDiffAnalyzer,
            codeQualityAnalyzer,
            new ConfidenceScorer());

        var session = createSessionWithChanges();
        var issues = new List<ReviewIssue>
        {
            new ReviewIssue(
                ReviewSeverity.Warning,
                ReviewCategory.CodeQuality,
                "Issue at line",
                "src/Test.cs:42 (column info)",
                ConfidenceLevel.Low)
        };

        var result = await validator.ValidateAsync(issues, session, "/test", CancellationToken.None);

        Assert.Single(result);
        Assert.True(result[0].Confidence >= ConfidenceLevel.Medium);
    }

    [Fact]
    public async Task ValidateAsync_WithLocationWithoutColon_ExtractsFileOnly()
    {
        var validator = createValidator();
        var session = createSession();
        var issues = new List<ReviewIssue>
        {
            new ReviewIssue(
                ReviewSeverity.Info,
                ReviewCategory.Architecture,
                "Architectural issue",
                "src/FileWithoutLine.cs",
                ConfidenceLevel.Low)
        };

        var result = await validator.ValidateAsync(issues, session, "/test", CancellationToken.None);

        Assert.Single(result);
    }

    [Fact]
    public async Task ValidateAsync_WithLocationWithInvalidLineNumber_HandlesGracefully()
    {
        var validator = createValidator();
        var session = createSession();
        var issues = new List<ReviewIssue>
        {
            new ReviewIssue(
                ReviewSeverity.Warning,
                ReviewCategory.CodeQuality,
                "Issue with bad line",
                "src/File.cs:abc",
                ConfidenceLevel.Low)
        };

        var result = await validator.ValidateAsync(issues, session, "/test", CancellationToken.None);

        Assert.Single(result);
    }

    [Fact]
    public async Task ValidateAsync_WithEmptyLocation_HandlesGracefully()
    {
        var validator = createValidator();
        var session = createSession();
        var issues = new List<ReviewIssue>
        {
            new ReviewIssue(
                ReviewSeverity.Info,
                ReviewCategory.Architecture,
                "Issue without location",
                string.Empty,
                ConfidenceLevel.Low)
        };

        var result = await validator.ValidateAsync(issues, session, "/test", CancellationToken.None);

        Assert.Single(result);
    }
}
