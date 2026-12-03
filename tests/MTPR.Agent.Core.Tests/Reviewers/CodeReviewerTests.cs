using MTPR.Agent.Core.Abstractions.Repositories;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Models.Repositories;
using MTPR.Agent.Core.Reviewers;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Reviewers;

public sealed partial class CodeReviewerTests : UnitTest
{
    private static CodeReviewer createReviewer() =>
        new CodeReviewer(
            new StubGitAnalyzer(),
            new StubGitDiffAnalyzer(),
            new StubCodeQualityAnalyzer(),
            new StubCoverageAnalyzer());

    [Fact]
    public async Task ReviewAsync_WhenNoChanges_ReturnsWarning()
    {
        var session = new CodingSession();
        var sut = createReviewer();

        var report = await sut.ReviewAsync(session, "/workspace", CancellationToken.None);

        report.Issues.Should().ContainSingle();
        report.Issues[0].Severity.Should().Be(ReviewSeverity.Warning);
        report.Issues[0].Category.Should().Be(ReviewCategory.CodeQuality);
        report.Issues[0].Description.Should().Contain("No changes");
    }

    [Fact]
    public async Task ReviewAsync_WhenProductionChangedWithoutTests_ReturnsWarning()
    {
        var session = new CodingSession();
        session.RecordChange("src/Project/Class.cs");
        session.RecordBuild(true);
        session.RecordTests(true, 5);

        var sut = createReviewer();

        var report = await sut.ReviewAsync(session, "/workspace", CancellationToken.None);

        report.Issues.Should().Contain(i => 
            i.Severity == ReviewSeverity.Warning 
            && i.Category == ReviewCategory.TestCoverage
            && i.Description.Contains("no test files"));
    }

    [Fact]
    public async Task ReviewAsync_WhenNoTestsExecuted_ReturnsError()
    {
        var session = new CodingSession();
        session.RecordChange("src/Project/Class.cs");
        session.RecordBuild(true);
        session.RecordTests(true, 0);

        var sut = createReviewer();

        var report = await sut.ReviewAsync(session, "/workspace", CancellationToken.None);

        report.Issues.Should().Contain(i =>
            i.Severity == ReviewSeverity.Error
            && i.Category == ReviewCategory.TestCoverage
            && i.Description.Contains("No tests were executed"));
    }

    [Fact]
    public async Task ReviewAsync_WhenTooManyProductionFilesChanged_ReturnsWarning()
    {
        var session = new CodingSession();
        for (int i = 0; i < 15; i++)
        {
            session.RecordChange($"src/Project/Class{i}.cs");
        }
        session.RecordBuild(true);
        session.RecordTests(true, 10);

        var sut = createReviewer();

        var report = await sut.ReviewAsync(session, "/workspace", CancellationToken.None);

        report.Issues.Should().Contain(i =>
            i.Severity == ReviewSeverity.Warning
            && i.Category == ReviewCategory.CodeQuality
            && i.Description.Contains("production files were changed"));
    }

    [Fact]
    public async Task ReviewAsync_WhenMultipleLayersChanged_ReturnsInfo()
    {
        var session = new CodingSession();
        session.RecordChange("src/Project/Abstractions/IService.cs");
        session.RecordChange("src/Project/Models/Entity.cs");
        session.RecordChange("src/Project/Tools/Tool.cs");
        session.RecordChange("src/Project/Parsers/Parser.cs");
        session.RecordChange("tests/Project.Tests/ServiceTests.cs");
        session.RecordBuild(true);
        session.RecordTests(true, 5);

        var sut = createReviewer();

        var report = await sut.ReviewAsync(session, "/workspace", CancellationToken.None);

        report.Issues.Should().Contain(i =>
            i.Category == ReviewCategory.Architecture
            && i.Description.Contains("architectural layers"));
    }

    [Fact]
    public async Task ReviewAsync_WhenAllGood_ReturnsNoIssues()
    {
        var session = new CodingSession();
        session.RecordChange("src/Project/Class.cs");
        session.RecordChange("tests/Project.Tests/ClassTests.cs");
        session.RecordBuild(true);
        session.RecordTests(true, 5);

        var sut = createReviewer();

        var report = await sut.ReviewAsync(session, "/workspace", CancellationToken.None);

        report.Issues.Should().BeEmpty();
        report.Summary.Should().Contain("No issues");
    }

    [Fact]
    public async Task ReviewAsync_NullSession_ThrowsArgumentNullException()
    {
        var sut = createReviewer();

        var act = async () => await sut.ReviewAsync(null!, "/workspace", CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact]
    public async Task ReviewAsync_NullWorkspaceRoot_ThrowsArgumentException()
    {
        var session = new CodingSession();
        var sut = createReviewer();

        var act = async () => await sut.ReviewAsync(session, null!, CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task ReviewAsync_ReportsUnknownChangesAndDirtyRepository()
    {
        var session = new CodingSession();
        session.RecordChange();
        var git = NSubstitute.Substitute.For<IGitAnalyzer>();
        git.AnalyzeAsync(NSubstitute.Arg.Any<string>(), NSubstitute.Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new GitInfo(true, "main", false, [])));

        var sut = new CodeReviewer(
            git,
            new StubGitDiffAnalyzer(),
            new StubCodeQualityAnalyzer(),
            new StubCoverageAnalyzer());

        var report = await sut.ReviewAsync(session, "/workspace", CancellationToken.None);

        report.Issues.Should().Contain(issue => issue.Description.Contains("unknown locations"));
        report.Issues.Should().Contain(issue => issue.Description.Contains("Uncommitted changes"));
    }

    [Fact]
    public async Task ReviewAsync_ReportsMultipleChangedAbstractions()
    {
        var session = new CodingSession();
        session.RecordChange("src/Abstractions/One.cs");
        session.RecordChange("src/Abstractions/Two.cs");
        session.RecordChange("src/Abstractions/Three.cs");
        session.RecordChange("src/Implementation.cs");

        var report = await createReviewer().ReviewAsync(session, "/workspace", CancellationToken.None);

        report.Issues.Should().Contain(issue => issue.Description.Contains("interface stability"));
    }

    [Fact]
    public async Task ReviewAsync_ContinuesWhenGitAnalysisFails()
    {
        var session = new CodingSession();
        session.RecordChange("src/Class.cs");
        var git = NSubstitute.Substitute.For<IGitAnalyzer>();
        git.AnalyzeAsync(NSubstitute.Arg.Any<string>(), NSubstitute.Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException<GitInfo>(new InvalidOperationException()));

        var sut = new CodeReviewer(
            git,
            new StubGitDiffAnalyzer(),
            new StubCodeQualityAnalyzer(),
            new StubCoverageAnalyzer());

        var report = await sut.ReviewAsync(session, "/workspace", CancellationToken.None);

        report.Issues.Should().Contain(issue => issue.Category == ReviewCategory.TestCoverage);
    }

    [Fact]
    public async Task ReviewAsync_AcceptsTestOnlyChangesInOtherSupportedLanguages()
    {
        var session = new CodingSession();
        session.RecordChange("tests/Tests.fs");
        session.RecordChange("tests/Tests.vb");
        session.RecordTests(true, 3);

        var report = await createReviewer().ReviewAsync(session, "/workspace", CancellationToken.None);

        report.Issues.Should().BeEmpty();
    }

    [Fact]
    public async Task ReviewAsync_WhenTestsFailed_SkipsTestCoverageAnalysis()
    {
        var session = new CodingSession();
        session.RecordChange("src/Project/Class.cs");
        session.RecordChange("tests/Project.Tests/ClassTests.cs");
        session.RecordBuild(true);
        session.RecordTests(false, 5);

        var sut = createReviewer();

        var report = await sut.ReviewAsync(session, "/workspace", CancellationToken.None);

        report.Issues.Should().NotContain(i => i.Category == ReviewCategory.TestCoverage);
    }

    [Fact]
    public async Task ReviewAsync_WhenNotGitRepository_SkipsGitChecks()
    {
        var session = new CodingSession();
        session.RecordChange("src/Project/Class.cs");
        session.RecordBuild(true);
        session.RecordTests(true, 5);
        
        var git = NSubstitute.Substitute.For<IGitAnalyzer>();
        git.AnalyzeAsync(NSubstitute.Arg.Any<string>(), NSubstitute.Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new GitInfo(false, "", false, [])));

        var sut = new CodeReviewer(
            git,
            new StubGitDiffAnalyzer(),
            new StubCodeQualityAnalyzer(),
            new StubCoverageAnalyzer());

        var report = await sut.ReviewAsync(session, "/workspace", CancellationToken.None);

        report.Issues.Should().NotContain(i => i.Description.Contains("Uncommitted"));
    }

    [Fact]
    public async Task ReviewAsync_GeneratesCorrectSummaryWithMixedSeverities()
    {
        var session = new CodingSession();
        for (int i = 0; i < 12; i++)
        {
            session.RecordChange($"src/Project/File{i}.cs");
        }
        session.RecordChange("src/Project/Abstractions/Interface1.cs");
        session.RecordChange("src/Project/Abstractions/Interface2.cs");
        session.RecordChange("src/Project/Abstractions/Interface3.cs");
        session.RecordChange("src/Project/Tools/Tool.cs");
        session.RecordChange("src/Project/Models/Model.cs");
        session.RecordChange("src/Project/Parsers/Parser.cs");
        session.RecordBuild(true);
        session.RecordTests(true, 0);

        var report = await createReviewer().ReviewAsync(session, "/workspace", CancellationToken.None);

        var errorCount = report.Issues.Count(i => i.Severity == ReviewSeverity.Error);
        var warningCount = report.Issues.Count(i => i.Severity == ReviewSeverity.Warning);
        var infoCount = report.Issues.Count(i => i.Severity == ReviewSeverity.Info);

        errorCount.Should().BeGreaterThan(0);
        warningCount.Should().BeGreaterThan(0);
        infoCount.Should().BeGreaterThan(0);
        report.Summary.Should().Contain("must be revised");
    }

    [Fact]
    public async Task ReviewAsync_WhenLowLineCoverage_ReportsWarning()
    {
        var session = new CodingSession();
        session.RecordChange("src/Project/Class.cs");
        session.RecordBuild(true);
        session.RecordTests(true, 10);

        var coverage = new CoverageInfo(
            lineRate: 0.5,
            branchRate: 0.9,
            linesCovered: 50,
            linesValid: 100,
            branchesCovered: 90,
            branchesValid: 100,
            packages: new List<PackageCoverage>());

        var coverageAnalyzer = NSubstitute.Substitute.For<ICoverageAnalyzer>();
        coverageAnalyzer
            .AnalyzeAsync(NSubstitute.Arg.Any<string>(), NSubstitute.Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<CoverageInfo?>(coverage));

        var sut = new CodeReviewer(
            new StubGitAnalyzer(),
            new StubGitDiffAnalyzer(),
            new StubCodeQualityAnalyzer(),
            coverageAnalyzer);

        var report = await sut.ReviewAsync(session, "/workspace", CancellationToken.None);

        report.Issues.Should().Contain(
            i => i.Category == ReviewCategory.TestCoverage
            && i.Severity == ReviewSeverity.Warning
            && i.Description.Contains("Line coverage is 50"));
    }

    [Fact]
    public async Task ReviewAsync_WhenLowBranchCoverage_ReportsWarning()
    {
        var session = new CodingSession();
        session.RecordChange("src/Project/Class.cs");
        session.RecordBuild(true);
        session.RecordTests(true, 10);

        var coverage = new CoverageInfo(
            lineRate: 0.95,
            branchRate: 0.6,
            linesCovered: 95,
            linesValid: 100,
            branchesCovered: 60,
            branchesValid: 100,
            packages: new List<PackageCoverage>());

        var coverageAnalyzer = NSubstitute.Substitute.For<ICoverageAnalyzer>();
        coverageAnalyzer
            .AnalyzeAsync(NSubstitute.Arg.Any<string>(), NSubstitute.Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<CoverageInfo?>(coverage));

        var sut = new CodeReviewer(
            new StubGitAnalyzer(),
            new StubGitDiffAnalyzer(),
            new StubCodeQualityAnalyzer(),
            coverageAnalyzer);

        var report = await sut.ReviewAsync(session, "/workspace", CancellationToken.None);

        report.Issues.Should().Contain(
            i => i.Category == ReviewCategory.TestCoverage
            && i.Severity == ReviewSeverity.Warning
            && i.Description.Contains("Branch coverage is 60"));
    }

    [Fact]
    public async Task ReviewAsync_WhenPackageWithLowCoverage_ReportsInfo()
    {
        var session = new CodingSession();
        session.RecordChange("src/Project/Class.cs");
        session.RecordBuild(true);
        session.RecordTests(true, 10);

        var package = new PackageCoverage(
            "MTPR.Agent.Core",
            lineRate: 0.7,
            branchRate: 0.9,
            classes: new List<ClassCoverage>());

        var coverage = new CoverageInfo(
            lineRate: 0.85,
            branchRate: 0.9,
            linesCovered: 85,
            linesValid: 100,
            branchesCovered: 90,
            branchesValid: 100,
            packages: new List<PackageCoverage> { package });

        var coverageAnalyzer = NSubstitute.Substitute.For<ICoverageAnalyzer>();
        coverageAnalyzer
            .AnalyzeAsync(NSubstitute.Arg.Any<string>(), NSubstitute.Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<CoverageInfo?>(coverage));

        var sut = new CodeReviewer(
            new StubGitAnalyzer(),
            new StubGitDiffAnalyzer(),
            new StubCodeQualityAnalyzer(),
            coverageAnalyzer);

        var report = await sut.ReviewAsync(session, "/workspace", CancellationToken.None);

        report.Issues.Should().Contain(
            i => i.Category == ReviewCategory.TestCoverage
            && i.Severity == ReviewSeverity.Info
            && i.Description.Contains("MTPR.Agent.Core"));
    }

    [Fact]
    public async Task ReviewAsync_WhenClassWithZeroCoverage_ReportsWarning()
    {
        var session = new CodingSession();
        session.RecordChange("src/Project/Class.cs");
        session.RecordBuild(true);
        session.RecordTests(true, 10);

        var cls = new ClassCoverage(
            "UncoveredClass",
            "src/UncoveredClass.cs",
            lineRate: 0.0,
            branchRate: 0.0);

        var package = new PackageCoverage(
            "MTPR.Agent.Core",
            lineRate: 0.85,
            branchRate: 0.9,
            classes: new List<ClassCoverage> { cls });

        var coverage = new CoverageInfo(
            lineRate: 0.85,
            branchRate: 0.9,
            linesCovered: 85,
            linesValid: 100,
            branchesCovered: 90,
            branchesValid: 100,
            packages: new List<PackageCoverage> { package });

        var coverageAnalyzer = NSubstitute.Substitute.For<ICoverageAnalyzer>();
        coverageAnalyzer
            .AnalyzeAsync(NSubstitute.Arg.Any<string>(), NSubstitute.Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<CoverageInfo?>(coverage));

        var sut = new CodeReviewer(
            new StubGitAnalyzer(),
            new StubGitDiffAnalyzer(),
            new StubCodeQualityAnalyzer(),
            coverageAnalyzer);

        var report = await sut.ReviewAsync(session, "/workspace", CancellationToken.None);

        report.Issues.Should().Contain(
            i => i.Category == ReviewCategory.TestCoverage
            && i.Severity == ReviewSeverity.Warning
            && i.Description.Contains("UncoveredClass"));
    }
}
