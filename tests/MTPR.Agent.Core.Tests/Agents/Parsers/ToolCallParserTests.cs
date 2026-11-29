using MTPR.Agent.Core.Parsers;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Agents.Parsers;

public sealed class ToolCallParserTests : UnitTest
{
    private readonly ToolCallParser parser = new();

    [Fact]
    public void Parse_Should_ReturnFinalAnswer_When_NoBlocks()
    {
        var actual = parser.Parse("All done.", "c");

        actual.IsFinalAnswer.Should().BeTrue();
        actual.Text.Should().Be("All done.");
    }

    [Fact]
    public void Parse_Should_ReturnCallsAndText_When_BlocksAreValid()
    {
        const string content = "Reading.\n```tool_call\n{\"name\":\"read_file\",\"arguments\":{\"path\":\"a\"}}\n```\n" +
            "```tool_call\n{\"name\":\"list_directory\"}\n```";

        var actual = parser.Parse(content, "c");

        actual.Text.Should().Be("Reading.");
        actual.Calls.Select(call => call.Id).Should().Equal("c-1", "c-2");
        actual.Calls.Select(call => call.Name).Should().Equal("read_file", "list_directory");
        actual.IsFinalAnswer.Should().BeFalse();
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("{\"arguments\":{}}")]
    [InlineData("{\"name\":\" \"}")]
    [InlineData("{\"name\":1}")]
    public void Parse_Should_ReturnError_When_BlockIsMalformed(string json)
    {
        var actual = parser.Parse($"```tool_call\n{json}\n```", "c");

        actual.Calls.Should().BeEmpty();
        actual.Errors.Should().HaveCount(1);
        actual.IsFinalAnswer.Should().BeFalse();
    }
}
