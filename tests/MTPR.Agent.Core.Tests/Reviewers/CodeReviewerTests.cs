using FluentAssertions;
using MTPR.Agent.Core.Abstractions.Repositories;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Models.Repositories;
using MTPR.Agent.Core.Reviewers;

namespace MTPR.Agent.Core.Tests.Reviewers;

public sealed partial class CodeReviewerTests
{
    [Fact]
    public async Task ReviewAsync_WhenNoChanges_ReturnsWarning()
    {
        var session = new CodingSession();
        var sut = new CodeReviewer(new StubGitAnalyzer(), new StubCodeAnalyzer());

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

        var sut = new CodeReviewer(new StubGitAnalyzer(), new StubCodeAnalyzer());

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

        var sut = new CodeReviewer(new StubGitAnalyzer(), new StubCodeAnalyzer());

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

        var sut = new CodeReviewer(new StubGitAnalyzer(), new StubCodeAnalyzer());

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

        var sut = new CodeReviewer(new StubGitAnalyzer(), new StubCodeAnalyzer());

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

        var sut = new CodeReviewer(new StubGitAnalyzer(), new StubCodeAnalyzer());

        var report = await sut.ReviewAsync(session, "/workspace", CancellationToken.None);

        report.Issues.Should().BeEmpty();
        report.Summary.Should().Contain("No issues");
    }

    [Fact]
    public async Task ReviewAsync_NullSession_ThrowsArgumentNullException()
    {
        var sut = new CodeReviewer(new StubGitAnalyzer(), new StubCodeAnalyzer());

        var act = async () => await sut.ReviewAsync(null!, "/workspace", CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact]
    public async Task ReviewAsync_NullWorkspaceRoot_ThrowsArgumentException()
    {
        var session = new CodingSession();
        var sut = new CodeReviewer(new StubGitAnalyzer(), new StubCodeAnalyzer());

        var act = async () => await sut.ReviewAsync(session, null!, CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
    }
}
