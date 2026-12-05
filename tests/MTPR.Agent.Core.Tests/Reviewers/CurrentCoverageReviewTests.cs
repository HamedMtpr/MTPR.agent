using MTPR.Agent.Core.Abstractions.Coding;
using MTPR.Agent.Core.Abstractions.Repositories;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Models.Repositories;
using MTPR.Agent.Core.Reviewers;
using MTPR.Agent.Core.Tests.Tools;

namespace MTPR.Agent.Core.Tests.Reviewers;

public sealed class CurrentCoverageReviewTests : WorkspaceTestBase
{
    [Theory]
    [InlineData("valid")]
    [InlineData("valid-sources")]
    [InlineData("missing")]
    [InlineData("stale")]
    [InlineData("invalid")]
    [InlineData("missing-lines")]
    [InlineData("stale-working")]
    [InlineData("stale-committed")]
    [InlineData("stale-untracked")]
    [InlineData("no-reports")]
    [InlineData("no-tests")]
    [InlineData("invalid-counts")]
    [InlineData("oversized")]
    [InlineData("no-filename")]
    public async Task Review_UsesOnlyCurrentCoverageForChangedSource(string scenario)
    {
        Directory.CreateDirectory(PathOf("src"));
        await File.WriteAllTextAsync(PathOf("src/A.cs"), "class A {}", TestContext.Current.CancellationToken);
        var changes = new ReviewChangeInput("patch", "", []);
        var session = new CodingSession();
        session.SetTaskRequirements("Change A");
        session.RecordChange("src/A.cs");
        session.RecordTests(true, 3);
        var className = scenario == "missing" ? "src/Other.cs" : scenario == "no-filename" ? "" : "src/A.cs";
        var lines = scenario == "missing-lines" ? "" : "<lines><line number=\"1\" hits=\"1\" /></lines>";
        var padding = scenario == "oversized" ? new string('a', 1024 * 1024) : "";
        var validLines = scenario == "invalid-counts" ? "-1" : "1";
        var sources = scenario == "valid-sources" ? $"<sources><source>{Root}</source></sources>" : "";
        var xml = scenario == "invalid" ? "<not-coverage />" : $"<coverage lines-valid=\"{validLines}\" lines-covered=\"1\" branches-valid=\"0\" branches-covered=\"0\">{sources}<packages><package><classes><class filename=\"{className}\" name=\"{padding}\">{lines}</class></classes></package></packages></coverage>";
        var testedChanges = scenario switch
        {
            "stale" => changes with { StagedDiff = "old" },
            "stale-working" => changes with { WorkingTreeDiff = "old" },
            "stale-committed" => changes with { CommittedDiff = "old" },
            "stale-untracked" => changes with { UntrackedFiles = [new UntrackedReviewFile("old", "YQ==")] },
            _ => changes
        };

        if (scenario == "no-tests")
        {
            session.RecordTests(false, 0);
        }

        session.SetTestCoverage(new CoverageEvidence(testedChanges, scenario == "no-reports" ? [] : [xml]));
        var collector = Substitute.For<IReviewChangeInputCollector>();
        collector.CollectAsync(Root, Arg.Any<CancellationToken>()).Returns(changes);
        var independent = Substitute.For<ISubstantiveReviewer>();
        independent.ReviewAsync(Arg.Any<string>(), Arg.Any<ReviewChangeInput>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Array.Empty<ReviewIssue>());
        var git = Substitute.For<IGitAnalyzer>();
        git.AnalyzeAsync(Root, Arg.Any<CancellationToken>()).Returns(GitInfo.NotRepository);
        var quality = Substitute.For<ICodeQualityAnalyzer>();
        quality.AnalyzeAsync(Root, Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>()).Returns(Array.Empty<CodeQualityIssue>());
        var reviewer = new CodeReviewer(git, Substitute.For<IGitDiffAnalyzer>(), quality, Substitute.For<ICoverageAnalyzer>(),
            changeInputCollector: collector, substantiveReviewer: independent);

        var report = await reviewer.ReviewAsync(session, Root, TestContext.Current.CancellationToken);

        if (scenario is "valid" or "valid-sources")
        {
            report.IncompleteReasons.Should().BeEmpty();
            await independent.Received(1).ReviewAsync("Change A", changes,
                Arg.Is<string>(evidence => evidence.Contains("src/A.cs") && evidence.Contains("hits")), Arg.Any<CancellationToken>());
        }
        else
        {
            report.IncompleteReasons.Should().Contain(reason => reason.Contains("coverage", StringComparison.OrdinalIgnoreCase));
            await independent.DidNotReceive().ReviewAsync(Arg.Any<string>(), Arg.Any<ReviewChangeInput>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        }
    }

    [Fact]
    public async Task Review_IncludesUntrackedFilesInCoverageValidation()
    {
        Directory.CreateDirectory(PathOf("src"));
        await File.WriteAllTextAsync(PathOf("src/New.cs"), "class New {}", TestContext.Current.CancellationToken);
        var untrackedFile = new UntrackedReviewFile("src/New.cs", Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("class New {}")));
        var changes = new ReviewChangeInput("", "", [untrackedFile]);
        var session = new CodingSession();
        session.SetTaskRequirements("Add New");
        session.RecordTests(true, 1);
        var xml = $"<coverage lines-valid=\"1\" lines-covered=\"1\" branches-valid=\"0\" branches-covered=\"0\"><packages><package><classes><class filename=\"src/New.cs\" name=\"\"><lines><line number=\"1\" hits=\"1\" /></lines></class></classes></package></packages></coverage>";
        session.SetTestCoverage(new CoverageEvidence(changes, [xml]));
        var collector = Substitute.For<IReviewChangeInputCollector>();
        collector.CollectAsync(Root, Arg.Any<CancellationToken>()).Returns(changes);
        var independent = Substitute.For<ISubstantiveReviewer>();
        independent.ReviewAsync(Arg.Any<string>(), Arg.Any<ReviewChangeInput>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Array.Empty<ReviewIssue>());
        var git = Substitute.For<IGitAnalyzer>();
        git.AnalyzeAsync(Root, Arg.Any<CancellationToken>()).Returns(GitInfo.NotRepository);
        var quality = Substitute.For<ICodeQualityAnalyzer>();
        quality.AnalyzeAsync(Root, Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>()).Returns(Array.Empty<CodeQualityIssue>());
        var reviewer = new CodeReviewer(git, Substitute.For<IGitDiffAnalyzer>(), quality, Substitute.For<ICoverageAnalyzer>(),
            changeInputCollector: collector, substantiveReviewer: independent);

        var report = await reviewer.ReviewAsync(session, Root, TestContext.Current.CancellationToken);

        report.IncompleteReasons.Should().BeEmpty();
        await independent.Received(1).ReviewAsync("Add New", changes,
            Arg.Is<string>(evidence => evidence.Contains("src/New.cs") && evidence.Contains("hits")), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Review_HandlesQuotedPathsInGitDiff()
    {
        Directory.CreateDirectory(PathOf("src"));
        await File.WriteAllTextAsync(PathOf("src/File With Spaces.cs"), "class FileWithSpaces {}", TestContext.Current.CancellationToken);
        var diff = "diff --git \"a/src/File With Spaces.cs\" \"b/src/File With Spaces.cs\"\n" +
                   "index 1234567..abcdefg 100644\n" +
                   "--- \"a/src/File With Spaces.cs\"\n" +
                   "+++ \"b/src/File With Spaces.cs\"\n" +
                   "@@ -1 +1,2 @@\n" +
                   " class FileWithSpaces {}\n" +
                   "+// comment\n";
        var changes = new ReviewChangeInput(diff, "", []);
        var session = new CodingSession();
        session.SetTaskRequirements("Update file with spaces");
        session.RecordTests(true, 1);
        var xml = "<coverage lines-valid=\"1\" lines-covered=\"1\" branches-valid=\"0\" branches-covered=\"0\"><packages><package><classes><class filename=\"src/File With Spaces.cs\" name=\"\"><lines><line number=\"1\" hits=\"1\" /></lines></class></classes></package></packages></coverage>";
        session.SetTestCoverage(new CoverageEvidence(changes, [xml]));
        var collector = Substitute.For<IReviewChangeInputCollector>();
        collector.CollectAsync(Root, Arg.Any<CancellationToken>()).Returns(changes);
        var independent = Substitute.For<ISubstantiveReviewer>();
        independent.ReviewAsync(Arg.Any<string>(), Arg.Any<ReviewChangeInput>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Array.Empty<ReviewIssue>());
        var git = Substitute.For<IGitAnalyzer>();
        git.AnalyzeAsync(Root, Arg.Any<CancellationToken>()).Returns(GitInfo.NotRepository);
        var quality = Substitute.For<ICodeQualityAnalyzer>();
        quality.AnalyzeAsync(Root, Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>()).Returns(Array.Empty<CodeQualityIssue>());
        var reviewer = new CodeReviewer(git, Substitute.For<IGitDiffAnalyzer>(), quality, Substitute.For<ICoverageAnalyzer>(),
            changeInputCollector: collector, substantiveReviewer: independent);

        var report = await reviewer.ReviewAsync(session, Root, TestContext.Current.CancellationToken);

        report.IncompleteReasons.Should().BeEmpty();
        await independent.Received(1).ReviewAsync("Update file with spaces", changes,
            Arg.Is<string>(evidence => evidence.Contains("src/File With Spaces.cs") && evidence.Contains("hits")), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Review_HandlesOctalEscapedPathsInGitDiff()
    {
        Directory.CreateDirectory(PathOf("src"));
        var fileName = "src/فایل.cs";
        await File.WriteAllTextAsync(PathOf(fileName), "class MyClass {}", TestContext.Current.CancellationToken);
        var diff = "diff --git \"a/src/\\331\\201\\330\\247\\333\\214\\331\\204.cs\" \"b/src/\\331\\201\\330\\247\\333\\214\\331\\204.cs\"\n" +
                   "index 1234567..abcdefg 100644\n" +
                   "--- \"a/src/\\331\\201\\330\\247\\333\\214\\331\\204.cs\"\n" +
                   "+++ \"b/src/\\331\\201\\330\\247\\333\\214\\331\\204.cs\"\n" +
                   "@@ -1 +1,2 @@\n" +
                   " class MyClass {}\n" +
                   "+// comment\n";
        var changes = new ReviewChangeInput(diff, "", []);
        var session = new CodingSession();
        session.SetTaskRequirements("Update Persian file");
        session.RecordTests(true, 1);
        var xml = $"<coverage lines-valid=\"1\" lines-covered=\"1\" branches-valid=\"0\" branches-covered=\"0\"><packages><package><classes><class filename=\"{fileName}\" name=\"\"><lines><line number=\"1\" hits=\"1\" /></lines></class></classes></package></packages></coverage>";
        session.SetTestCoverage(new CoverageEvidence(changes, [xml]));
        var collector = Substitute.For<IReviewChangeInputCollector>();
        collector.CollectAsync(Root, Arg.Any<CancellationToken>()).Returns(changes);
        var independent = Substitute.For<ISubstantiveReviewer>();
        independent.ReviewAsync(Arg.Any<string>(), Arg.Any<ReviewChangeInput>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Array.Empty<ReviewIssue>());
        var git = Substitute.For<IGitAnalyzer>();
        git.AnalyzeAsync(Root, Arg.Any<CancellationToken>()).Returns(GitInfo.NotRepository);
        var quality = Substitute.For<ICodeQualityAnalyzer>();
        quality.AnalyzeAsync(Root, Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>()).Returns(Array.Empty<CodeQualityIssue>());
        var reviewer = new CodeReviewer(git, Substitute.For<IGitDiffAnalyzer>(), quality, Substitute.For<ICoverageAnalyzer>(),
            changeInputCollector: collector, substantiveReviewer: independent);

        var report = await reviewer.ReviewAsync(session, Root, TestContext.Current.CancellationToken);

        report.IncompleteReasons.Should().BeEmpty();
        await independent.Received(1).ReviewAsync("Update Persian file", changes,
            Arg.Is<string>(evidence => evidence.Contains(fileName) && evidence.Contains("hits")), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Review_HandlesTabEscapedPathsInGitDiff()
    {
        Directory.CreateDirectory(PathOf("src"));
        // Create file with actual tab character in name
        var fileName = "src/file\twith\ttab.cs";
        await File.WriteAllTextAsync(PathOf(fileName), "class TabFile {}", TestContext.Current.CancellationToken);
        // Git escapes tabs as \t in diff output
        var diff = "diff --git \"a/src/file\\twith\\ttab.cs\" \"b/src/file\\twith\\ttab.cs\"\n" +
                   "index 1234567..abcdefg 100644\n" +
                   "--- \"a/src/file\\twith\\ttab.cs\"\n" +
                   "+++ \"b/src/file\\twith\\ttab.cs\"\n" +
                   "@@ -1 +1,2 @@\n" +
                   " class TabFile {}\n" +
                   "+// comment\n";
        var changes = new ReviewChangeInput(diff, "", []);
        var session = new CodingSession();
        session.SetTaskRequirements("Update file with tab");
        session.RecordTests(true, 1);
        // Coverage XML uses actual file path with tab
        var xml = $"<coverage lines-valid=\"1\" lines-covered=\"1\" branches-valid=\"0\" branches-covered=\"0\"><packages><package><classes><class filename=\"{fileName}\" name=\"\"><lines><line number=\"1\" hits=\"1\" /></lines></class></classes></package></packages></coverage>";
        session.SetTestCoverage(new CoverageEvidence(changes, [xml]));
        var collector = Substitute.For<IReviewChangeInputCollector>();
        collector.CollectAsync(Root, Arg.Any<CancellationToken>()).Returns(changes);
        var independent = Substitute.For<ISubstantiveReviewer>();
        independent.ReviewAsync(Arg.Any<string>(), Arg.Any<ReviewChangeInput>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Array.Empty<ReviewIssue>());
        var git = Substitute.For<IGitAnalyzer>();
        git.AnalyzeAsync(Root, Arg.Any<CancellationToken>()).Returns(GitInfo.NotRepository);
        var quality = Substitute.For<ICodeQualityAnalyzer>();
        quality.AnalyzeAsync(Root, Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>()).Returns(Array.Empty<CodeQualityIssue>());
        var reviewer = new CodeReviewer(git, Substitute.For<IGitDiffAnalyzer>(), quality, Substitute.For<ICoverageAnalyzer>(),
            changeInputCollector: collector, substantiveReviewer: independent);

        var report = await reviewer.ReviewAsync(session, Root, TestContext.Current.CancellationToken);

        report.IncompleteReasons.Should().BeEmpty();
        // JSON will escape the tab character
        await independent.Received(1).ReviewAsync("Update file with tab", changes,
            Arg.Is<string>(evidence => evidence.Contains("file\\twith\\ttab.cs") && evidence.Contains("hits")), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Review_HandlesQuoteEscapedPathsInGitDiff()
    {
        Directory.CreateDirectory(PathOf("src"));
        // Create file with actual quote character in name
        var fileName = "src/file\"quote.cs";
        await File.WriteAllTextAsync(PathOf(fileName), "class QuoteFile {}", TestContext.Current.CancellationToken);
        // Git escapes quotes as \" in diff output
        var diff = "diff --git \"a/src/file\\\"quote.cs\" \"b/src/file\\\"quote.cs\"\n" +
                   "index 1234567..abcdefg 100644\n" +
                   "--- \"a/src/file\\\"quote.cs\"\n" +
                   "+++ \"b/src/file\\\"quote.cs\"\n" +
                   "@@ -1 +1,2 @@\n" +
                   " class QuoteFile {}\n" +
                   "+// comment\n";
        var changes = new ReviewChangeInput(diff, "", []);
        var session = new CodingSession();
        session.SetTaskRequirements("Update file with quote");
        session.RecordTests(true, 1);
        // XML uses actual filename; quote needs to be XML-escaped as &quot;
        var xmlFileName = fileName.Replace("\"", "&quot;");
        var xml = $"<coverage lines-valid=\"1\" lines-covered=\"1\" branches-valid=\"0\" branches-covered=\"0\"><packages><package><classes><class filename=\"{xmlFileName}\" name=\"\"><lines><line number=\"1\" hits=\"1\" /></lines></class></classes></package></packages></coverage>";
        session.SetTestCoverage(new CoverageEvidence(changes, [xml]));
        var collector = Substitute.For<IReviewChangeInputCollector>();
        collector.CollectAsync(Root, Arg.Any<CancellationToken>()).Returns(changes);
        var independent = Substitute.For<ISubstantiveReviewer>();
        independent.ReviewAsync(Arg.Any<string>(), Arg.Any<ReviewChangeInput>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Array.Empty<ReviewIssue>());
        var git = Substitute.For<IGitAnalyzer>();
        git.AnalyzeAsync(Root, Arg.Any<CancellationToken>()).Returns(GitInfo.NotRepository);
        var quality = Substitute.For<ICodeQualityAnalyzer>();
        quality.AnalyzeAsync(Root, Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>()).Returns(Array.Empty<CodeQualityIssue>());
        var reviewer = new CodeReviewer(git, Substitute.For<IGitDiffAnalyzer>(), quality, Substitute.For<ICoverageAnalyzer>(),
            changeInputCollector: collector, substantiveReviewer: independent);

        var report = await reviewer.ReviewAsync(session, Root, TestContext.Current.CancellationToken);

        report.IncompleteReasons.Should().BeEmpty();
        // JSON will escape the quote character
        await independent.Received(1).ReviewAsync("Update file with quote", changes,
            Arg.Is<string>(evidence => evidence.Contains("file\\\"quote.cs") && evidence.Contains("hits")), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Review_HandlesBackslashEscapedPathsInGitDiff()
    {
        Directory.CreateDirectory(PathOf("src"));
        // Create file with actual backslash in name
        var fileName = "src/file\\back.cs";
        await File.WriteAllTextAsync(PathOf(fileName), "class BackslashFile {}", TestContext.Current.CancellationToken);
        // Git escapes backslashes as \\ in diff output
        var diff = "diff --git \"a/src/file\\\\back.cs\" \"b/src/file\\\\back.cs\"\n" +
                   "index 1234567..abcdefg 100644\n" +
                   "--- \"a/src/file\\\\back.cs\"\n" +
                   "+++ \"b/src/file\\\\back.cs\"\n" +
                   "@@ -1 +1,2 @@\n" +
                   " class BackslashFile {}\n" +
                   "+// comment\n";
        var changes = new ReviewChangeInput(diff, "", []);
        var session = new CodingSession();
        session.SetTaskRequirements("Update file with backslash");
        session.RecordTests(true, 1);
        // Coverage XML uses actual file path with backslash
        var xml = $"<coverage lines-valid=\"1\" lines-covered=\"1\" branches-valid=\"0\" branches-covered=\"0\"><packages><package><classes><class filename=\"{fileName}\" name=\"\"><lines><line number=\"1\" hits=\"1\" /></lines></class></classes></package></packages></coverage>";
        session.SetTestCoverage(new CoverageEvidence(changes, [xml]));
        var collector = Substitute.For<IReviewChangeInputCollector>();
        collector.CollectAsync(Root, Arg.Any<CancellationToken>()).Returns(changes);
        var independent = Substitute.For<ISubstantiveReviewer>();
        independent.ReviewAsync(Arg.Any<string>(), Arg.Any<ReviewChangeInput>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Array.Empty<ReviewIssue>());
        var git = Substitute.For<IGitAnalyzer>();
        git.AnalyzeAsync(Root, Arg.Any<CancellationToken>()).Returns(GitInfo.NotRepository);
        var quality = Substitute.For<ICodeQualityAnalyzer>();
        quality.AnalyzeAsync(Root, Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>()).Returns(Array.Empty<CodeQualityIssue>());
        var reviewer = new CodeReviewer(git, Substitute.For<IGitDiffAnalyzer>(), quality, Substitute.For<ICoverageAnalyzer>(),
            changeInputCollector: collector, substantiveReviewer: independent);

        var report = await reviewer.ReviewAsync(session, Root, TestContext.Current.CancellationToken);

        report.IncompleteReasons.Should().BeEmpty();
        // JSON will escape the backslash character
        await independent.Received(1).ReviewAsync("Update file with backslash", changes,
            Arg.Is<string>(evidence => evidence.Contains("file\\\\back.cs") && evidence.Contains("hits")), Arg.Any<CancellationToken>());
    }
}
