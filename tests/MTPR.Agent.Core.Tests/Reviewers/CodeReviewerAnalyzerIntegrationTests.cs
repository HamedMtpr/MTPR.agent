using MTPR.Agent.Core.Abstractions.Repositories;
using MTPR.Agent.Core.Abstractions.Coding;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Models.Repositories;
using MTPR.Agent.Core.Policies;
using MTPR.Agent.Core.Reviewers;
using MTPR.Agent.Core.Tests.Tools;

namespace MTPR.Agent.Core.Tests.Reviewers;

public sealed class CodeReviewerAnalyzerIntegrationTests : WorkspaceTestBase
{
    [Fact]
    public async Task ReviewAsync_RecordsIndependentChangeInput()
    {
        var collector = Substitute.For<IReviewChangeInputCollector>();
        var input = new ReviewChangeInput("staged", "working", [new UntrackedReviewFile("new.txt", "eA==")]);
        collector.CollectAsync(Root, Arg.Any<CancellationToken>()).Returns(input);
        var reviewer = new CodeReviewer(Substitute.For<IGitAnalyzer>(), Substitute.For<IGitDiffAnalyzer>(),
            Substitute.For<ICodeQualityAnalyzer>(), Substitute.For<ICoverageAnalyzer>(), changeInputCollector: collector);

        var report = await reviewer.ReviewAsync(new CodingSession(), Root, TestContext.Current.CancellationToken);

        report.ChangeInput.Should().Be(input);
        report.IncompleteReasons.Should().Contain(reason => reason.Contains("separate substantive reviewer"));
    }

    [Fact]
    public async Task ReviewAsync_WhenChangeInputFails_ReportsIncompleteReason()
    {
        var collector = Substitute.For<IReviewChangeInputCollector>();
        collector.CollectAsync(Root, Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException<ReviewChangeInput>(new InvalidOperationException("unavailable")));
        var reviewer = new CodeReviewer(Substitute.For<IGitAnalyzer>(), Substitute.For<IGitDiffAnalyzer>(),
            Substitute.For<ICodeQualityAnalyzer>(), Substitute.For<ICoverageAnalyzer>(), changeInputCollector: collector);

        var report = await reviewer.ReviewAsync(new CodingSession(), Root, TestContext.Current.CancellationToken);

        report.ChangeInput.Should().BeNull();
        report.IncompleteReasons.Should().Contain("Change input collection failed: unavailable");
    }

    [Fact]
    public async Task ReviewAsync_WithoutIndependentReviewer_BlocksCompletion()
    {
        var session = new CodingSession();
        session.RecordBuild(true);
        session.RecordTests(true, 1);
        var reviewer = new CodeReviewer(Substitute.For<IGitAnalyzer>(), Substitute.For<IGitDiffAnalyzer>(),
            Substitute.For<ICodeQualityAnalyzer>(), Substitute.For<ICoverageAnalyzer>());
        session.SetReview(await reviewer.ReviewAsync(session, Root, TestContext.Current.CancellationToken));
        var criteria = new VerifiedChangesCompletionCriteria(Root, Substitute.For<ISolutionParser>(), Substitute.For<IProjectParser>());

        var unmet = await criteria.GetUnmetAsync(session, TestContext.Current.CancellationToken);

        unmet.Should().ContainSingle().Which.Should().Contain("separate substantive reviewer");
    }

    [Fact]
    public async Task ReviewAsync_ReportsAnalyzerFindings()
    {
        var session = new CodingSession();
        session.RecordChange("src/Production.cs");
        session.RecordTests(true, 4);
        await File.WriteAllTextAsync(PathOf("coverage.cobertura.xml"), "<coverage />", TestContext.Current.CancellationToken);
        var git = Substitute.For<IGitAnalyzer>();
        git.AnalyzeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(new GitInfo(true, "main", false, []));
        var diff = Substitute.For<IGitDiffAnalyzer>();
        diff.AnalyzeDiffAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(
            new List<FileDiff> { new("src/Deleted.cs", FileChangeType.Deleted, null, 501, 3, []) });
        var quality = Substitute.For<ICodeQualityAnalyzer>();
        quality.AnalyzeAsync(Arg.Any<string>(), Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>()).Returns(
            new List<CodeQualityIssue>
            {
                new("src/Production.cs", 1, CodeQualitySeverity.Error, "error", "Error issue"),
                new("src/Production.cs", 2, CodeQualitySeverity.Warning, "warning", "Warning issue"),
                new("src/Production.cs", 3, CodeQualitySeverity.Info, "info", "Info issue")
            });
        var coverage = Substitute.For<ICoverageAnalyzer>();
        coverage.AnalyzeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(
            new CoverageInfo(0.5, 0.5, 5, 10, 5, 10,
                [new PackageCoverage("Example", 0.5, 0.5, [new ClassCoverage("Missing", "src/Missing.cs", 0, 0)])]));

        var report = await new CodeReviewer(git, diff, quality, coverage).ReviewAsync(session, Root, TestContext.Current.CancellationToken);

        report.Issues.Should().Contain(issue => issue.Description.Contains("501 lines added"));
        report.Issues.Should().Contain(issue => issue.Description.Contains("production file(s) deleted"));
        report.Issues.Should().Contain(issue => issue.Description.Contains("Large change"));
        report.Issues.Should().Contain(issue => issue.Description.Contains("Error issue") && issue.Severity == ReviewSeverity.Error);
        report.Issues.Should().Contain(issue => issue.Description.Contains("Warning issue") && issue.Severity == ReviewSeverity.Warning);
        report.Issues.Should().Contain(issue => issue.Description.Contains("Info issue") && issue.Severity == ReviewSeverity.Info);
        report.Issues.Should().Contain(issue => issue.Description.Contains("Line coverage"));
        report.Issues.Should().Contain(issue => issue.Description.Contains("Branch coverage"));
        report.Issues.Should().Contain(issue => issue.Description.Contains("Package 'Example'"));
        report.Issues.Should().Contain(issue => issue.Description.Contains("Class 'Missing'"));
        var qualityFinding = report.Issues.Single(issue => issue.Description == "Error issue");
        qualityFinding.Evidence!.HasStaticAnalysis.Should().BeTrue();
        qualityFinding.Evidence.FileLocation.Should().Be("src/Production.cs");
        var coverageFinding = report.Issues.Single(issue => issue.Description.Contains("Line coverage"));
        coverageFinding.Evidence!.CoverageReportPath.Should().Be(PathOf("coverage.cobertura.xml"));
        coverageFinding.Evidence.HasCoverageData.Should().BeFalse();
    }

    [Fact]
    public async Task ReviewAsync_ContinuesWhenAnalyzersFail()
    {
        var session = new CodingSession();
        session.RecordChange("src/Production.cs");
        session.RecordTests(true, 4);
        await File.WriteAllTextAsync(PathOf("coverage.cobertura.xml"), "<coverage />", TestContext.Current.CancellationToken);
        var git = Substitute.For<IGitAnalyzer>();
        git.AnalyzeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(new GitInfo(true, "main", false, []));
        var diff = Substitute.For<IGitDiffAnalyzer>();
        diff.AnalyzeDiffAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException<IReadOnlyList<FileDiff>>(new InvalidOperationException()));
        var quality = Substitute.For<ICodeQualityAnalyzer>();
        quality.AnalyzeAsync(Arg.Any<string>(), Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException<IReadOnlyList<CodeQualityIssue>>(new InvalidOperationException()));
        var coverage = Substitute.For<ICoverageAnalyzer>();
        coverage.AnalyzeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException<CoverageInfo?>(new InvalidOperationException()));

        var report = await new CodeReviewer(git, diff, quality, coverage).ReviewAsync(session, Root, TestContext.Current.CancellationToken);

        report.Issues.Should().Contain(issue => issue.Description.Contains("Uncommitted"));
        report.Issues.Should().Contain(issue => issue.Category == ReviewCategory.TestCoverage);
        report.IncompleteReasons.Should().Contain("Git diff analysis failed.");
        report.IncompleteReasons.Should().Contain("Code quality analysis failed.");
        report.IncompleteReasons.Should().Contain("Coverage analysis failed.");
    }

    [Fact]
    public async Task ReviewAsync_ReportsFailedGitAndSecondaryAnalysis()
    {
        var session = new CodingSession();
        session.RecordChange("src/Production.cs");
        var git = Substitute.For<IGitAnalyzer>();
        git.AnalyzeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException<GitInfo>(new InvalidOperationException()));
        var validator = Substitute.For<IIndependentReviewValidator>();
        validator.ValidateAsync(Arg.Any<List<ReviewIssue>>(), Arg.Any<CodingSession>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException<List<ReviewIssue>>(new InvalidOperationException()));

        var report = await new CodeReviewer(git, Substitute.For<IGitDiffAnalyzer>(),
            Substitute.For<ICodeQualityAnalyzer>(), Substitute.For<ICoverageAnalyzer>(), validator)
            .ReviewAsync(session, Root, TestContext.Current.CancellationToken);

        report.IncompleteReasons.Should().Contain("Git status analysis failed.");
        report.IncompleteReasons.Should().Contain("The secondary analysis failed.");
    }

    [Fact]
    public async Task ReviewAsync_DoesNotWarnForHighCoverage()
    {
        var session = new CodingSession();
        session.RecordChange("src/Example.cs");
        session.RecordChange("tests/ExampleTests.cs");
        session.RecordTests(true, 4);
        await File.WriteAllTextAsync(PathOf("coverage.cobertura.xml"), "<coverage />", TestContext.Current.CancellationToken);
        var git = Substitute.For<IGitAnalyzer>();
        git.AnalyzeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(GitInfo.NotRepository);
        var coverage = Substitute.For<ICoverageAnalyzer>();
        coverage.AnalyzeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(
            new CoverageInfo(1, 1, 10, 10, 10, 10,
                [new PackageCoverage("Example", 1, 1, [new ClassCoverage("Covered", "src/Covered.cs", 1, 1)])]));

        var report = await new CodeReviewer(git, Substitute.For<IGitDiffAnalyzer>(), Substitute.For<ICodeQualityAnalyzer>(), coverage)
            .ReviewAsync(session, Root, TestContext.Current.CancellationToken);

        report.Issues.Should().BeEmpty();
    }

    [Fact]
    public async Task ReviewAsync_SkipsInvalidCoverageAndChecksAlternativeReport()
    {
        var session = new CodingSession();
        session.RecordChange("tests/ExampleTests.cs");
        session.RecordTests(true, 4);
        Directory.CreateDirectory(PathOf("TestResults"));
        await File.WriteAllTextAsync(PathOf("coverage.cobertura.xml"), "invalid", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(PathOf("TestResults/coverage.cobertura-1-example.xml"), "valid", TestContext.Current.CancellationToken);
        var git = Substitute.For<IGitAnalyzer>();
        git.AnalyzeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(GitInfo.NotRepository);
        var coverage = Substitute.For<ICoverageAnalyzer>();
        coverage.AnalyzeAsync(PathOf("coverage.cobertura.xml"), Arg.Any<CancellationToken>()).Returns((CoverageInfo?)null);
        coverage.AnalyzeAsync(Arg.Is<string>(path => Path.GetFileName(path) == "coverage.cobertura-1-example.xml"), Arg.Any<CancellationToken>())
            .Returns(new CoverageInfo(0.5, 1, 5, 10, 10, 10, []));

        var report = await new CodeReviewer(git, Substitute.For<IGitDiffAnalyzer>(), Substitute.For<ICodeQualityAnalyzer>(), coverage)
            .ReviewAsync(session, Root, TestContext.Current.CancellationToken);

        report.Issues.Should().Contain(issue => issue.Description.Contains("Line coverage"));
    }

    [Fact]
    public async Task ReviewAsync_HandlesMissingCoverageReportsDirectory()
    {
        var session = new CodingSession();
        session.RecordChange("src/Example.cs");
        session.RecordChange("tests/ExampleTests.cs");
        session.RecordTests(true, 4);
        var git = Substitute.For<IGitAnalyzer>();
        git.AnalyzeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(GitInfo.NotRepository);

        var report = await new CodeReviewer(git, Substitute.For<IGitDiffAnalyzer>(), Substitute.For<ICodeQualityAnalyzer>(), Substitute.For<ICoverageAnalyzer>())
            .ReviewAsync(session, Root, TestContext.Current.CancellationToken);

        report.Issues.Should().BeEmpty();
    }

    [Fact]
    public async Task ReviewAsync_HandlesEmptyCoverageReportsDirectory()
    {
        var session = new CodingSession();
        session.RecordChange("src/Example.cs");
        session.RecordChange("tests/ExampleTests.cs");
        session.RecordTests(true, 4);
        Directory.CreateDirectory(PathOf("TestResults"));
        var git = Substitute.For<IGitAnalyzer>();
        git.AnalyzeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(GitInfo.NotRepository);

        var report = await new CodeReviewer(git, Substitute.For<IGitDiffAnalyzer>(), Substitute.For<ICodeQualityAnalyzer>(), Substitute.For<ICoverageAnalyzer>())
            .ReviewAsync(session, Root, TestContext.Current.CancellationToken);

        report.Issues.Should().BeEmpty();
    }
}
