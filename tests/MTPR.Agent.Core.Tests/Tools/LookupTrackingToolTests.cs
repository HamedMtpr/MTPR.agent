using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tools;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Tools;

public sealed class LookupTrackingToolTests : UnitTest
{
    private readonly CodingSession session = new();

    [Fact]
    public async Task ExecuteAsync_Should_KeepTheSearchWithWhatItReturned_ForTheReviewer()
    {
        var inner = new StubTool("search_documentation");
        var tool = new LookupTrackingTool(inner, session);
        var call = new ToolCall("call-1", "search_documentation", JsonTestData.Parse("{\n  \"query\": \"rules of the\\nloyalty program\"\n}"));

        var actual = await tool.ExecuteAsync(call, TestContext.Current.CancellationToken);

        // The call is passed on as it is, and its result comes back as it is.
        actual.Should().Be(new ToolResult("call-1", ToolStatus.Succeeded, "search_documentation"));
        inner.ExecutionCount.Should().Be(1);
        tool.Definition.Should().BeSameAs(inner.Definition);

        // The arguments are kept on one line, as the reviewer reads them in a list.
        session.Lookups.Should().Equal(new DocumentationLookup("search_documentation", "{ \"query\": \"rules of the\\nloyalty program\" }", "search_documentation"));
    }

    [Fact]
    public async Task ExecuteAsync_Should_KeepALongSearchAndALongResultWithinTheirLimits()
    {
        var found = Substitute.For<MTPR.Agent.Core.Abstractions.ITool>();
        found.Definition.Returns(new StubTool("search_documentation").Definition);
        found.ExecuteAsync(Arg.Any<ToolCall>(), Arg.Any<CancellationToken>())
            .Returns(call => new ToolResult(call.Arg<ToolCall>().Id, ToolStatus.Succeeded, "handbook.md:1: Rules\r\n" + new string('r', 5_000)));
        var tool = new LookupTrackingTool(found, session);
        var call = new ToolCall("call-1", "search_documentation", JsonTestData.Parse("{\"query\":\"" + new string('q', 400) + "\"}"));

        await tool.ExecuteAsync(call, TestContext.Current.CancellationToken);

        var lookup = session.Lookups.Should().ContainSingle().Subject;

        // The result is kept with line feeds, whatever system the search ran on, so that the reviewer reads the same everywhere.
        lookup.Arguments.Should().StartWith("{\"query\":\"qqq").And.EndWith("q [...]").And.HaveLength(306);
        lookup.Result.Should().StartWith("handbook.md:1: Rules\nrrr").And.EndWith("r [...]").And.HaveLength(4_006);
    }

    [Theory]
    [InlineData(ToolStatus.Failed)]
    [InlineData(ToolStatus.Denied)]
    public async Task ExecuteAsync_Should_KeepNothing_When_TheSearchDidNotSucceed(ToolStatus status)
    {
        var failing = Substitute.For<MTPR.Agent.Core.Abstractions.ITool>();
        failing.Definition.Returns(new StubTool("search_documentation").Definition);
        failing.ExecuteAsync(Arg.Any<ToolCall>(), Arg.Any<CancellationToken>())
            .Returns(call => new ToolResult(call.Arg<ToolCall>().Id, status, "The index cannot be read."));
        var tool = new LookupTrackingTool(failing, session);

        var actual = await tool.ExecuteAsync(new ToolCall("call-1", "search_documentation", JsonTestData.Parse("{}")), TestContext.Current.CancellationToken);

        actual.Should().Be(new ToolResult("call-1", status, "The index cannot be read."));
        session.Lookups.Should().BeEmpty();
    }
}
