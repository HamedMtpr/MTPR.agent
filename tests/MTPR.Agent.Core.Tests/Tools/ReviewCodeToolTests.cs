using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Tools;
using Mtpr.TestUtilities;
using AwesomeAssertions;

namespace MTPR.Agent.Core.Tests.Tools;
public sealed partial class ReviewCodeToolTests : UnitTest
{
    [Fact]
    public async Task ExecuteAsync_ReportsIncompleteReasons()
    {
        var reviewer = Substitute.For<MTPR.Agent.Core.Abstractions.Coding.ICodeReviewer>();
        reviewer.ReviewAsync(Arg.Any<CodingSession>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new ReviewReport([], "Review attempted.", ["Independent reviewer unavailable"]));
        var tool = new ReviewCodeTool(new CodingSession(), reviewer, "/workspace");
        var call = new ToolCall("1", "review_code", System.Text.Json.JsonSerializer.SerializeToElement(new { }));

        var result = await tool.ExecuteAsync(call, CancellationToken.None);

        result.Content.Should().Contain("Review incomplete:").And.Contain("Independent reviewer unavailable");
    }

    [Fact]
    public async Task ExecuteAsync_RecordsReviewInSession()
    {
        var session = new CodingSession();
        session.RecordChange("src/Class.cs");
        session.RecordChange("tests/ClassTests.cs");
        session.RecordBuild(true);
        session.RecordTests(true, 5);
        var reviewer = new FakeReviewer();
        var sut = new ReviewCodeTool(session, reviewer, "/workspace");
        var call = new ToolCall("1", "review_code",
            System.Text.Json.JsonSerializer.SerializeToElement(new { }));
        await sut.ExecuteAsync(call, CancellationToken.None);
        session.Review.Should().NotBeNull();
        session.Review!.Issues.Should().BeEmpty();
    }
    [Fact]
    public async Task ExecuteAsync_ReturnsFormattedReport()
    {
        var session = new CodingSession();
        session.RecordChange("src/Class.cs");
        session.RecordBuild(true);
        session.RecordTests(true, 0);
        var reviewer = new FakeReviewer();
        var sut = new ReviewCodeTool(session, reviewer, "/workspace");
        var call = new ToolCall("1", "review_code", System.Text.Json.JsonSerializer.SerializeToElement(new { }));
        var result = await sut.ExecuteAsync(call, CancellationToken.None);
        result.Status.Should().Be(ToolStatus.Succeeded);
        result.Content.Should().Contain("Code Review Report");
    }
    [Fact]
    public async Task ExecuteAsync_WhenIssuesFound_FormatsThemBySeverity()
    {
        var session = new CodingSession();
        var issues = new List<ReviewIssue>
        {
            new(ReviewSeverity.Error, ReviewCategory.TestCoverage, "Error 1", "src/Class.cs"),
            new(ReviewSeverity.Warning, ReviewCategory.CodeQuality, "Warning 1"),
            new(ReviewSeverity.Info, ReviewCategory.Architecture, "Info 1")
        };
        var reviewer = new FakeReviewer(issues);
        var sut = new ReviewCodeTool(session, reviewer, "/workspace");
        var call = new ToolCall("1", "review_code", System.Text.Json.JsonSerializer.SerializeToElement(new { }));
        var result = await sut.ExecuteAsync(call, CancellationToken.None);
        result.Content.Should().Contain("Error:");
        result.Content.Should().Contain("Warning:");
        result.Content.Should().Contain("Info:");
        result.Content.Should().Contain("[TestCoverage] Error 1");
        result.Content.Should().Contain("(src/Class.cs)");
        result.Content.Should().Contain("[CodeQuality] Warning 1");
        result.Content.Should().Contain("[Architecture] Info 1");
    }
    [Fact]
    public void Definition_HasCorrectName()
    {
        var session = new CodingSession();
        var reviewer = new FakeReviewer();
        var sut = new ReviewCodeTool(session, reviewer, "/workspace");
        sut.Definition.Name.Should().Be("review_code");
    }
    [Fact]
    public void Definition_HasDescription()
    {
        var session = new CodingSession();
        var reviewer = new FakeReviewer();
        var sut = new ReviewCodeTool(session, reviewer, "/workspace");
        sut.Definition.Description.Should().NotBeNullOrWhiteSpace();
        sut.Definition.Description.Should().Contain("Reviews");
    }
}
