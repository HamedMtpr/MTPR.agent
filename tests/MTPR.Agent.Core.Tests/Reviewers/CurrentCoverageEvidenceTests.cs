using MTPR.Agent.Core.Abstractions.Coding;
using MTPR.Agent.Core.Abstractions.Repositories;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Models.Repositories;
using MTPR.Agent.Core.Reviewers;
using MTPR.Agent.Core.Tests.Tools;

namespace MTPR.Agent.Core.Tests.Reviewers;

public sealed partial class CurrentCoverageReviewTests
{
    [Fact]
    public async Task Review_HandlesTabInFilename()
    {
        Directory.CreateDirectory(PathOf("src"));
        var fileName = "src/file\twith\ttabs.cs";
        await File.WriteAllTextAsync(PathOf(fileName), "class TabFile {}", TestContext.Current.CancellationToken);
        
        var diff = "diff --git \"a/src/file\\twith\\ttabs.cs\" \"b/src/file\\twith\\ttabs.cs\"\n" +
                   "@@ -0,0 +1 @@\n+class TabFile {}\n";
        var changes = new ReviewChangeInput(diff, "", []);
        var session = new CodingSession();
        session.SetTaskRequirements("Add file with tab in name");
        session.RecordTests(true, 1);
        
        var xml = $"<coverage lines-valid=\"1\" lines-covered=\"1\" branches-valid=\"0\" branches-covered=\"0\">" +
                  $"<packages><package><classes>" +
                  $"<class filename=\"{fileName}\" name=\"\"><lines><line number=\"1\" hits=\"1\" /></lines></class>" +
                  $"</classes></package></packages></coverage>";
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
        await independent.Received(1).ReviewAsync("Add file with tab in name", changes,
            Arg.Is<string>(evidence => evidence.Contains(fileName) || evidence.Contains("file\\twith\\ttabs.cs")), 
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Review_HandlesBackslashInFilename()
    {
        Directory.CreateDirectory(PathOf("src"));
        var fileName = "src/file\\name.cs";
        await File.WriteAllTextAsync(PathOf(fileName), "class BackslashFile {}", TestContext.Current.CancellationToken);
        
        var diff = "diff --git \"a/src/file\\\\name.cs\" \"b/src/file\\\\name.cs\"\n" +
                   "@@ -0,0 +1 @@\n+class BackslashFile {}\n";
        var changes = new ReviewChangeInput(diff, "", []);
        var session = new CodingSession();
        session.SetTaskRequirements("Add file with backslash in name");
        session.RecordTests(true, 1);
        
        var xml = $"<coverage lines-valid=\"1\" lines-covered=\"1\" branches-valid=\"0\" branches-covered=\"0\">" +
                  $"<packages><package><classes>" +
                  $"<class filename=\"{fileName}\" name=\"\"><lines><line number=\"1\" hits=\"1\" /></lines></class>" +
                  $"</classes></package></packages></coverage>";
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
        await independent.Received(1).ReviewAsync("Add file with backslash in name", changes,
            Arg.Is<string>(evidence => evidence.Contains(fileName) || evidence.Contains("file\\\\name.cs")), 
            Arg.Any<CancellationToken>());
    }
}
