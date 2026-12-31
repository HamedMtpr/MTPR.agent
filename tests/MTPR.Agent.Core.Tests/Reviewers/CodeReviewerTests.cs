using MTPR.Agent.Core.Abstractions.Repositories;
using MTPR.Agent.Core.Abstractions.Coding;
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
    public async Task ReviewAsync_WithoutSeparateReviewer_IsIncomplete()
    {
        var report = await createReviewer().ReviewAsync(new CodingSession(), "/workspace", CancellationToken.None);

        report.IncompleteReasons.Should().Contain(reason => reason.Contains("separate substantive reviewer"));
    }

    [Fact]
    public async Task ReviewAsync_InvokesSeparateReviewerWithTaskAndChanges()
    {
        var session = new CodingSession();
        session.SetTaskRequirements("Implement the requirement");
        session.RecordTests(true, 5);
        var changes = new ReviewChangeInput("staged patch", "", []);
        session.SetTestCoverage(new CoverageEvidence(changes, ["<coverage lines-valid=\"1\" lines-covered=\"1\" branches-valid=\"0\" branches-covered=\"0\"><packages /></coverage>"]));
        var collector = Substitute.For<IReviewChangeInputCollector>();
        collector.CollectAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(changes);
        var independent = Substitute.For<ISubstantiveReviewer>();
        independent.ReviewAsync(Arg.Any<string>(), Arg.Any<ReviewChangeInput>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns([new ReviewIssue(ReviewSeverity.Error, ReviewCategory.PotentialRegression, "Broken behavior")]);
        var reviewer = new CodeReviewer(new StubGitAnalyzer(), new StubGitDiffAnalyzer(), new StubCodeQualityAnalyzer(), new StubCoverageAnalyzer(),
            changeInputCollector: collector, substantiveReviewer: independent);

        var report = await reviewer.ReviewAsync(session, "/workspace", CancellationToken.None);

        report.Issues.Should().Contain(issue => issue.Description == "Broken behavior" && issue.Severity == ReviewSeverity.Error);
        report.IncompleteReasons.Should().NotContain(reason => reason.Contains("coverage", StringComparison.OrdinalIgnoreCase));
        await independent.Received(1).ReviewAsync("Implement the requirement", changes, Arg.Is<string>(evidence => evidence.Contains("executed tests: 5")), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(0, "executed tests: 5. Calls that the host refused: none. Current-run coverage: ")]
    [InlineData(2, "Calls that the host refused: write_file {\"path\":\"deploy/1.txt\"} (The permissions do not allow call 1.); "
        + "write_file {\"path\":\"deploy/2.txt\"} (The permissions do not allow call 2.). Current-run coverage: ")]
    [InlineData(12, "write_file {\"path\":\"deploy/10.txt\"} (The permissions do not allow call 10.); and 2 more. Current-run coverage: ")]
    public async Task ReviewAsync_TellsTheSeparateReviewerWhichCallsTheHostRefused(int refusedCalls, string expected)
    {
        // The reviewer does not see the conversation. Without the refused calls it reports what the agent was not allowed to do as a defect.
        var session = new CodingSession();
        session.SetTaskRequirements("Implement the requirement");
        session.RecordTests(true, 5);
        var changes = new ReviewChangeInput("staged patch", "", []);
        session.SetTestCoverage(new CoverageEvidence(changes, ["<coverage lines-valid=\"1\" lines-covered=\"1\" branches-valid=\"0\" branches-covered=\"0\"><packages /></coverage>"]));

        foreach (var number in Enumerable.Range(1, refusedCalls))
        {
            session.RecordRefusedCall(new("write_file", $"{{\"path\":\"deploy/{number}.txt\"}}", $"The permissions do not allow call {number}."));
        }

        var collector = Substitute.For<IReviewChangeInputCollector>();
        collector.CollectAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(changes);
        var independent = Substitute.For<ISubstantiveReviewer>();
        independent.ReviewAsync(Arg.Any<string>(), Arg.Any<ReviewChangeInput>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns([]);
        var reviewer = new CodeReviewer(new StubGitAnalyzer(), new StubGitDiffAnalyzer(), new StubCodeQualityAnalyzer(), new StubCoverageAnalyzer(),
            changeInputCollector: collector, substantiveReviewer: independent);

        await reviewer.ReviewAsync(session, "/workspace", CancellationToken.None);

        await independent.Received(1).ReviewAsync("Implement the requirement", changes, Arg.Is<string>(evidence => evidence.Contains(expected)), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(0, ". Documentation that the author looked up: none")]
    [InlineData(2, ". Documentation that the author looked up: 2 search(es), each with what it returned.\n"
        + "[1] search_documentation {\"query\":\"rule 1\"} returned:\nrules.md:1: Rule 1\nThe text of rule 1.\n"
        + "[2] search_documentation {\"query\":\"rule 2\"} returned:\nrules.md:2: Rule 2\nThe text of rule 2.")]
    [InlineData(7, ". Documentation that the author looked up: 7 search(es), each with what it returned.\n"
        + "[1] search_documentation {\"query\":\"rule 1\"} returned:\nrules.md:1: Rule 1\nThe text of rule 1.\n"
        + "[2] search_documentation {\"query\":\"rule 2\"} returned:\nrules.md:2: Rule 2\nThe text of rule 2.\n"
        + "[3] search_documentation {\"query\":\"rule 3\"} returned:\nrules.md:3: Rule 3\nThe text of rule 3.\n"
        + "[4] search_documentation {\"query\":\"rule 4\"} returned:\nrules.md:4: Rule 4\nThe text of rule 4.\n"
        + "[5] search_documentation {\"query\":\"rule 5\"} returned:\nrules.md:5: Rule 5\nThe text of rule 5.\n"
        + "and 2 more")]
    public async Task ReviewAsync_TellsTheSeparateReviewerWhatTheAuthorLookedUpInTheDocumentation(int lookups, string expected)
    {
        // A run with a real model showed it: the task named rules in documentation outside of the repository. The reviewer does not see
        // the conversation, found no sign that the rules were looked up, and called its input insufficient, which no change could resolve.
        var session = new CodingSession();
        session.SetTaskRequirements("Implement the requirement");
        session.RecordTests(true, 5);
        var changes = new ReviewChangeInput("staged patch", "", []);
        session.SetTestCoverage(new CoverageEvidence(changes, ["<coverage lines-valid=\"1\" lines-covered=\"1\" branches-valid=\"0\" branches-covered=\"0\"><packages /></coverage>"]));

        foreach (var number in Enumerable.Range(1, lookups))
        {
            session.RecordLookup(new("search_documentation", $"{{\"query\":\"rule {number}\"}}", $"rules.md:{number}: Rule {number}\nThe text of rule {number}."));
        }

        var collector = Substitute.For<IReviewChangeInputCollector>();
        collector.CollectAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(changes);
        var independent = Substitute.For<ISubstantiveReviewer>();
        independent.ReviewAsync(Arg.Any<string>(), Arg.Any<ReviewChangeInput>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns([]);
        var reviewer = new CodeReviewer(new StubGitAnalyzer(), new StubGitDiffAnalyzer(), new StubCodeQualityAnalyzer(), new StubCoverageAnalyzer(),
            changeInputCollector: collector, substantiveReviewer: independent);

        await reviewer.ReviewAsync(session, "/workspace", CancellationToken.None);

        await independent.Received(1).ReviewAsync("Implement the requirement", changes, Arg.Is<string>(evidence => evidence.EndsWith(expected)), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ReviewAsync_WhenSeparateReviewerFails_StaysIncomplete()
    {
        var session = new CodingSession();
        session.SetTaskRequirements("Implement the requirement");
        session.RecordTests(true, 5);
        var changes = new ReviewChangeInput("", "", []);
        session.SetTestCoverage(new CoverageEvidence(changes, ["<coverage lines-valid=\"1\" lines-covered=\"1\" branches-valid=\"0\" branches-covered=\"0\"><packages /></coverage>"]));
        var collector = Substitute.For<IReviewChangeInputCollector>();
        collector.CollectAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(changes);
        var independent = Substitute.For<ISubstantiveReviewer>();
        independent.ReviewAsync(Arg.Any<string>(), Arg.Any<ReviewChangeInput>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException<IReadOnlyList<ReviewIssue>>(new InvalidOperationException("unavailable")));
        var reviewer = new CodeReviewer(new StubGitAnalyzer(), new StubGitDiffAnalyzer(), new StubCodeQualityAnalyzer(), new StubCoverageAnalyzer(),
            changeInputCollector: collector, substantiveReviewer: independent);

        var report = await reviewer.ReviewAsync(session, "/workspace", CancellationToken.None);

        report.IncompleteReasons.Should().Contain(reason => reason.Contains("independent review failed") && reason.Contains("unavailable"));
    }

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

    [Theory]
    [InlineData("src/Project/Class.cs")]
    [InlineData("src/Project/Class.CS")]
    public async Task ReviewAsync_WhenProductionChangedWithoutTests_ReturnsWarning(string file)
    {
        var session = new CodingSession();
        session.RecordChange(file);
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
        var git = Substitute.For<IGitAnalyzer>();
        git.AnalyzeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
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
        var git = Substitute.For<IGitAnalyzer>();
        git.AnalyzeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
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

        report.Issues.Should().ContainSingle(issue =>
            issue.Severity == ReviewSeverity.Info
            && issue.Category == ReviewCategory.TestCoverage
            && issue.Description.Contains("2 test file(s) changed without any production code changes"));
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
        
        var git = Substitute.For<IGitAnalyzer>();
        git.AnalyzeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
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
        var tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(tempDir);
        var testResultsDir = Path.Combine(tempDir, "TestResults");
        Directory.CreateDirectory(testResultsDir);
        var coverageFile = Path.Combine(testResultsDir, "coverage.cobertura.xml");
        File.WriteAllText(coverageFile, "<dummy/>");

        try
        {
            var session = new CodingSession();
            session.RecordChange("src/Project/Class.cs");
            session.RecordBuild(true);
            session.RecordTests(true, 10);

            var coverage = new CoverageInfo(
                0.5,
                0.9,
                50,
                100,
                90,
                100,
                new List<PackageCoverage>());

            var sut = new CodeReviewer(
                new StubGitAnalyzer(),
                new StubGitDiffAnalyzer(),
                new StubCodeQualityAnalyzer(),
                new StubCoverageAnalyzer(coverage));

            var report = await sut.ReviewAsync(session, tempDir, CancellationToken.None);

            report.Issues.Should().Contain(
                i => i.Category == ReviewCategory.TestCoverage
                && i.Severity == ReviewSeverity.Warning
                && i.Description.Contains("Line coverage is 50"));
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public async Task ReviewAsync_WhenLowBranchCoverage_ReportsWarning()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(tempDir);
        var testResultsDir = Path.Combine(tempDir, "TestResults");
        Directory.CreateDirectory(testResultsDir);
        var coverageFile = Path.Combine(testResultsDir, "coverage.cobertura.xml");
        File.WriteAllText(coverageFile, "<dummy/>");

        try
        {
            var session = new CodingSession();
            session.RecordChange("src/Project/Class.cs");
            session.RecordBuild(true);
            session.RecordTests(true, 10);

            var coverage = new CoverageInfo(
                0.95,
                0.6,
                95,
                100,
                60,
                100,
                new List<PackageCoverage>());

            var sut = new CodeReviewer(
                new StubGitAnalyzer(),
                new StubGitDiffAnalyzer(),
                new StubCodeQualityAnalyzer(),
                new StubCoverageAnalyzer(coverage));

            var report = await sut.ReviewAsync(session, tempDir, CancellationToken.None);

            report.Issues.Should().Contain(
                i => i.Category == ReviewCategory.TestCoverage
                && i.Severity == ReviewSeverity.Warning
                && i.Description.Contains("Branch coverage is 60"));
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public async Task ReviewAsync_WhenPackageWithLowCoverage_ReportsInfo()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(tempDir);
        var testResultsDir = Path.Combine(tempDir, "TestResults");
        Directory.CreateDirectory(testResultsDir);
        var coverageFile = Path.Combine(testResultsDir, "coverage.cobertura.xml");
        File.WriteAllText(coverageFile, "<dummy/>");

        try
        {
            var session = new CodingSession();
            session.RecordChange("src/Project/Class.cs");
            session.RecordBuild(true);
            session.RecordTests(true, 10);

            var package = new PackageCoverage(
                "MTPR.Agent.Core",
                0.7,
                0.9,
                new List<ClassCoverage>());

            var coverage = new CoverageInfo(
                0.85,
                0.9,
                85,
                100,
                90,
                100,
                new List<PackageCoverage> { package });

            var sut = new CodeReviewer(
                new StubGitAnalyzer(),
                new StubGitDiffAnalyzer(),
                new StubCodeQualityAnalyzer(),
                new StubCoverageAnalyzer(coverage));

            var report = await sut.ReviewAsync(session, tempDir, CancellationToken.None);

            report.Issues.Should().Contain(
                i => i.Category == ReviewCategory.TestCoverage
                && i.Severity == ReviewSeverity.Info
                && i.Description.Contains("MTPR.Agent.Core"));
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public async Task ReviewAsync_WhenClassWithZeroCoverage_ReportsWarning()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(tempDir);
        var testResultsDir = Path.Combine(tempDir, "TestResults");
        Directory.CreateDirectory(testResultsDir);
        var coverageFile = Path.Combine(testResultsDir, "coverage.cobertura.xml");
        File.WriteAllText(coverageFile, "<dummy/>");

        try
        {
            var session = new CodingSession();
            session.RecordChange("src/Project/Class.cs");
            session.RecordBuild(true);
            session.RecordTests(true, 10);

            var cls = new ClassCoverage(
                "UncoveredClass",
                "src/UncoveredClass.cs",
                0.0,
                0.0);

            var package = new PackageCoverage(
                "MTPR.Agent.Core",
                0.85,
                0.9,
                new List<ClassCoverage> { cls });

            var coverage = new CoverageInfo(
                0.85,
                0.9,
                85,
                100,
                90,
                100,
                new List<PackageCoverage> { package });

            var sut = new CodeReviewer(
                new StubGitAnalyzer(),
                new StubGitDiffAnalyzer(),
                new StubCodeQualityAnalyzer(),
                new StubCoverageAnalyzer(coverage));

            var report = await sut.ReviewAsync(session, tempDir, CancellationToken.None);

            report.Issues.Should().Contain(
                i => i.Category == ReviewCategory.TestCoverage
                && i.Severity == ReviewSeverity.Warning
                && i.Description.Contains("UncoveredClass"));
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public async Task ReviewAsync_WhenCoverageFileNotFound_ReturnsNoIssues()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(tempDir);
        // Note: NOT creating TestResults folder or coverage file

        try
        {
            var session = new CodingSession();
            session.RecordChange("src/Project/Class.cs");
            session.RecordChange("tests/Project.Tests/ClassTests.cs");
            session.RecordBuild(true);
            session.RecordTests(true, 10);

            var coverage = new CoverageInfo(
                0.95,
                0.95,
                95,
                100,
                95,
                100,
                new List<PackageCoverage>());

            var sut = new CodeReviewer(
                new StubGitAnalyzer(),
                new StubGitDiffAnalyzer(),
                new StubCodeQualityAnalyzer(),
                new StubCoverageAnalyzer(coverage));

            var report = await sut.ReviewAsync(session, tempDir, CancellationToken.None);

            // No coverage issues should be reported if file not found
            report.Issues
                .Where(i => i.Category == ReviewCategory.TestCoverage)
                .Should().BeEmpty();
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public async Task ReviewAsync_WhenCoveragePatternIsFilenameOnly_ExecutesNullCoalescingOperator()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(tempDir);

        // Create coverage file in root with filename matching the filename-only pattern
        var coverageFile = Path.Combine(tempDir, "coverage.cobertura-custom.xml");
        File.WriteAllText(coverageFile, "<dummy/>");

        try
        {
            var session = new CodingSession();
            session.RecordChange("src/Project/Class.cs");
            session.RecordChange("tests/Project.Tests/ClassTests.cs");
            session.RecordBuild(true);
            session.RecordTests(true, 10);

            var coverage = new CoverageInfo(
                0.95,
                0.95,
                95,
                100,
                95,
                100,
                new List<PackageCoverage>());

            var sut = new CodeReviewer(
                new StubGitAnalyzer(),
                new StubGitDiffAnalyzer(),
                new StubCodeQualityAnalyzer(),
                new StubCoverageAnalyzer(coverage));

            var report = await sut.ReviewAsync(session, tempDir, CancellationToken.None);

            // Should succeed - no test coverage issues for good coverage
            report.Issues
                .Where(i => i.Category == ReviewCategory.TestCoverage)
                .Should().BeEmpty();
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public async Task ReviewAsync_WhenNoValidCoverageFileExists_CompletesForeachWithoutProcessing()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(tempDir);

        // Create empty directory - no coverage files at all
        // This ensures foreach iterates through patterns but finds no matching files

        try
        {
            var session = new CodingSession();
            session.RecordChange("src/Project/Class.cs");
            session.RecordChange("tests/Project.Tests/ClassTests.cs");
            session.RecordBuild(true);
            session.RecordTests(true, 10);

            var coverage = new CoverageInfo(
                0.95,
                0.95,
                95,
                100,
                95,
                100,
                new List<PackageCoverage>());

            var sut = new CodeReviewer(
                new StubGitAnalyzer(),
                new StubGitDiffAnalyzer(),
                new StubCodeQualityAnalyzer(),
                new StubCoverageAnalyzer(coverage));

            var report = await sut.ReviewAsync(session, tempDir, CancellationToken.None);

            // No coverage files found, foreach loop exits without processing
            report.Issues
                .Where(i => i.Category == ReviewCategory.TestCoverage)
                .Should().BeEmpty();
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public async Task ReviewAsync_WithFilenameOnlyPattern_ExecutesEmptyDirectoryCheck()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(tempDir);

        // Create coverage file matching filename-only pattern
        // This triggers the string.IsNullOrEmpty(dir) check in the new logic
        var coverageFile = Path.Combine(tempDir, "coverage.cobertura-custom.xml");
        File.WriteAllText(coverageFile, "<dummy/>");

        try
        {
            var session = new CodingSession();
            session.RecordChange("src/Project/Class.cs");
            session.RecordChange("tests/Project.Tests/ClassTests.cs");
            session.RecordBuild(true);
            session.RecordTests(true, 10);

            var coverage = new CoverageInfo(
                0.95,
                0.95,
                95,
                100,
                95,
                100,
                new List<PackageCoverage>());

            var sut = new CodeReviewer(
                new StubGitAnalyzer(),
                new StubGitDiffAnalyzer(),
                new StubCodeQualityAnalyzer(),
                new StubCoverageAnalyzer(coverage));

            var report = await sut.ReviewAsync(session, tempDir, CancellationToken.None);

            report.Issues
                .Where(i => i.Category == ReviewCategory.TestCoverage)
                .Should().BeEmpty();
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public async Task ReviewAsync_WhenWildcardPatternMatchesNoFiles_SkipsProcessing()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        var testResultsDir = Path.Combine(tempDir, "TestResults");
        Directory.CreateDirectory(testResultsDir);

        // Create TestResults directory but with NO files matching the wildcard pattern
        // This exercises Directory.GetFiles() returning empty array for a specific subdirectory
        // while the directory itself exists

        try
        {
            var session = new CodingSession();
            session.RecordChange("src/Project/Class.cs");
            session.RecordChange("tests/Project.Tests/ClassTests.cs");
            session.RecordBuild(true);
            session.RecordTests(true, 10);

            var coverage = new CoverageInfo(
                0.95,
                0.95,
                95,
                100,
                95,
                100,
                new List<PackageCoverage>());

            var sut = new CodeReviewer(
                new StubGitAnalyzer(),
                new StubGitDiffAnalyzer(),
                new StubCodeQualityAnalyzer(),
                new StubCoverageAnalyzer(coverage));

            var report = await sut.ReviewAsync(session, tempDir, CancellationToken.None);

            // No matching files for the wildcard patterns, foreach loop is skipped
            report.Issues
                .Where(i => i.Category == ReviewCategory.TestCoverage)
                .Should().BeEmpty();
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public async Task ReviewAsync_WhenAbstractionsModified_ReturnsRegressionWarning()
    {
        // Arrange
        var session = new CodingSession();
        session.RecordChange("/src/Abstractions/IService.cs");
        var reviewer = createReviewer();

        // Act
        var report = await reviewer.ReviewAsync(session, "/workspace", CancellationToken.None);

        // Assert
        report.Issues
            .Where(i => i.Category == ReviewCategory.PotentialRegression)
            .Should().Contain(i => i.Description.Contains("interface", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ReviewAsync_WhenFactoriesModified_ReturnsRegressionWarning()
    {
        // Arrange
        var session = new CodingSession();
        session.RecordChange("/src/Factories/ServiceFactory.cs");
        var reviewer = createReviewer();

        // Act
        var report = await reviewer.ReviewAsync(session, "/workspace", CancellationToken.None);

        // Assert
        report.Issues
            .Where(i => i.Category == ReviewCategory.PotentialRegression)
            .Should().Contain(i => i.Description.Contains("factory", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ReviewAsync_WhenPoliciesModified_ReturnsRegressionInfo()
    {
        // Arrange
        var session = new CodingSession();
        session.RecordChange("/src/Policies/ReviewPolicy.cs");
        var reviewer = createReviewer();

        // Act
        var report = await reviewer.ReviewAsync(session, "/workspace", CancellationToken.None);

        // Assert
        report.Issues
            .Where(i => i.Category == ReviewCategory.PotentialRegression && i.Severity == ReviewSeverity.Info)
            .Should().Contain(i => i.Description.Contains("policy", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ReviewAsync_WhenPublicContractChanged_ReturnsAPIContractWarning()
    {
        // Arrange
        var session = new CodingSession();
        session.RecordChange("/src/Abstractions/ICoder.cs");
        session.RecordChange("/src/Implementations/Coder.cs");
        var reviewer = createReviewer();

        // Act
        var report = await reviewer.ReviewAsync(session, "/workspace", CancellationToken.None);

        // Assert
        report.Issues
            .Where(i => i.Category == ReviewCategory.PotentialRegression)
            .Should().Contain(i => i.Description.Contains("public contract", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ReviewAsync_WhenModelFilesChanged_ReturnsAPIContractInfo()
    {
        // Arrange
        var session = new CodingSession();
        session.RecordChange("/src/Models/ReviewReport.cs");
        var reviewer = createReviewer();

        // Act
        var report = await reviewer.ReviewAsync(session, "/workspace", CancellationToken.None);

        // Assert
        report.Issues
            .Where(i => i.Category == ReviewCategory.PotentialRegression && i.Severity == ReviewSeverity.Info)
            .Should().Contain(i => i.Description.Contains("model", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ReviewAsync_WhenManyProductionFilesChangedWithoutTests_ReturnsComplexityWarning()
    {
        // Arrange
        var session = new CodingSession();
        for (int i = 1; i <= 6; i++)
        {
            session.RecordChange($"/src/Component{i}/Service{i}.cs");
        }
        var reviewer = createReviewer();

        // Act
        var report = await reviewer.ReviewAsync(session, "/workspace", CancellationToken.None);

        // Assert
        report.Issues
            .Where(i => i.Category == ReviewCategory.PotentialRegression)
            .Should().Contain(i => i.Description.Contains("production file", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ReviewAsync_WhenHighChangeAcrossLayers_ReturnsComplexityWarning()
    {
        // Arrange
        var session = new CodingSession();
        for (int i = 1; i <= 16; i++)
        {
            if (i % 3 == 0)
            {
                session.RecordChange($"/src/Abstractions/IService{i}.cs");
            }
            else if (i % 3 == 1)
            {
                session.RecordChange($"/src/Models/Model{i}.cs");
            }
            else
            {
                session.RecordChange($"/src/Tools/Tool{i}.cs");
            }
        }
        var reviewer = createReviewer();

        // Act
        var report = await reviewer.ReviewAsync(session, "/workspace", CancellationToken.None);

        // Assert
        report.Issues
            .Where(i => i.Category == ReviewCategory.CodeQuality)
            .Should().Contain(i => i.Description.Contains("High complexity", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ReviewAsync_WhenProductionChangedWithoutCorrespondingTests_ReturnsTestEffectivenessInfo()
    {
        // Arrange
        var session = new CodingSession();
        session.RecordChange("/src/Service.cs");
        session.RecordChange("/src/Handler.cs");
        var reviewer = createReviewer();

        // Act
        var report = await reviewer.ReviewAsync(session, "/workspace", CancellationToken.None);

        // Assert
        report.Issues
            .Where(i => i.Category == ReviewCategory.TestCoverage && i.Severity == ReviewSeverity.Info)
            .Should().Contain(i => i.Description.Contains("No test changes", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ReviewAsync_WhenManyProductionFilesChangedWithoutCorrespondingTests_ReturnsTestEffectivenessWarning()
    {
        // Arrange
        var session = new CodingSession();
        for (int i = 1; i <= 5; i++)
        {
            session.RecordChange($"/src/Service{i}.cs");
        }
        var reviewer = createReviewer();

        // Act
        var report = await reviewer.ReviewAsync(session, "/workspace", CancellationToken.None);

        // Assert
        report.Issues
            .Where(i => i.Category == ReviewCategory.TestCoverage)
            .Should().Contain(i => i.Description.Contains("production file", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ReviewAsync_WhenTestOnlyChangesWithoutProduction_ReturnsTestEffectivenessInfo()
    {
        // Arrange
        var session = new CodingSession();
        session.RecordChange("/tests/ServiceTests.cs");
        session.RecordTests(true, 5);
        var reviewer = createReviewer();

        // Act
        var report = await reviewer.ReviewAsync(session, "/workspace", CancellationToken.None);

        // Assert
        report.Issues
            .Where(i => i.Category == ReviewCategory.TestCoverage && i.Severity == ReviewSeverity.Info)
            .Should().Contain(i => i.Description.Contains("test file", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ReviewAsync_WhenAbstractionsAndImplementationsWithTests_ReturnsMultipleRegressionIssues()
    {
        // Arrange
        var session = new CodingSession();
        session.RecordChange("/src/Abstractions/IAnalyzer.cs");
        session.RecordChange("/src/Abstractions/IParser.cs");
        session.RecordChange("/src/Implementations/Analyzer.cs");
        session.RecordChange("/tests/AnalyzerTests.cs");
        var reviewer = createReviewer();

        // Act
        var report = await reviewer.ReviewAsync(session, "/workspace", CancellationToken.None);

        // Assert
        var regressionIssues = report.Issues
            .Where(i => i.Category == ReviewCategory.PotentialRegression)
            .ToList();
        regressionIssues.Should().HaveCountGreaterThan(1);
        regressionIssues.Should().Contain(i => i.Description.Contains("interface", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ReviewAsync_WhenCorrespondingTestFileExists_NoTestEffectivenessWarning()
    {
        // Arrange
        var session = new CodingSession();
        session.RecordChange("/src/Service.cs");
        session.RecordChange("/tests/ServiceTests.cs");
        var reviewer = createReviewer();

        // Act
        var report = await reviewer.ReviewAsync(session, "/workspace", CancellationToken.None);

        // Assert
        report.Issues
            .Where(i => i.Category == ReviewCategory.TestCoverage && i.Severity == ReviewSeverity.Info)
            .Should().NotContain(i => i.Description.Contains("No test changes", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ReviewAsync_WhenManyProductionFilesHaveTests_DoesNotReportMissingTests()
    {
        var session = new CodingSession();
        for (var index = 1; index <= 6; index++)
        {
            session.RecordChange($"src/Service{index}.cs");
            session.RecordChange($"tests/Service{index}Tests.cs");
        }

        var report = await createReviewer().ReviewAsync(session, "/workspace", CancellationToken.None);

        report.Issues.Should().NotContain(issue =>
            issue.Category == ReviewCategory.PotentialRegression
            && issue.Description.Contains("no test files were added"));
    }

    [Fact]
    public async Task ReviewAsync_WhenManyFilesChangeInOneLayer_DoesNotReportCrossLayerComplexity()
    {
        var session = new CodingSession();
        for (var index = 1; index <= 16; index++)
        {
            session.RecordChange($"src/Models/Model{index}.cs");
        }

        var report = await createReviewer().ReviewAsync(session, "/workspace", CancellationToken.None);

        report.Issues.Should().NotContain(issue => issue.Description.Contains("High complexity"));
    }

    [Fact]
    public async Task ReviewAsync_WhenUnrelatedTestsChange_ReportsTestOnlyChanges()
    {
        var session = new CodingSession();
        session.RecordChange("src/Service.cs");
        session.RecordChange("tests/ServiceTests.cs");
        session.RecordChange("tests/OtherTests.cs");
        session.RecordChange("tests/");
        session.RecordTests(true, 3);

        var report = await createReviewer().ReviewAsync(session, "/workspace", CancellationToken.None);

        report.Issues.Should().Contain(issue =>
            issue.Severity == ReviewSeverity.Info
            && issue.Category == ReviewCategory.TestCoverage
            && issue.Description.Contains("2 test file(s) changed without corresponding production changes"));
    }
}
