using MTPR.Agent.Core.Builders;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Options;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Agents.Builders;

public sealed class SystemPromptBuilderTests : UnitTest
{
    private static readonly ToolDefinition[] tools = [new("read_file", "Reads a file", JsonTestData.Parse("{}"))];

    [Fact]
    public void Build_Should_ListToolsAndExplainProtocol()
    {
        var actual = new SystemPromptBuilder().Build(tools, ToolCallForm.Text);

        actual.Should().Contain("tool_call");
        actual.Should().Contain("- read_file: Reads a file");
    }

    [Theory]
    [InlineData(ToolCallForm.Native)]
    [InlineData(ToolCallForm.Auto)]
    public void Build_Should_LeaveOutTheProtocolAndTheTools_When_TheToolsComeWithTheRequests(ToolCallForm form)
    {
        var actual = new SystemPromptBuilder().Build(tools, form);

        // The tools go with every request in the native form, so the instructions neither describe a block nor list the tools.
        actual.Should().Contain("Call the tools through the tool calling of the conversation, never in the text of a reply.");
        actual.Should().NotContain("tool_call").And.NotContain("read_file").And.NotContain("Arguments schema");
    }

    [Fact]
    public void Build_Should_RefuseMissingTools()
    {
        var build = () => new SystemPromptBuilder().Build(null!, ToolCallForm.Text);

        build.Should().Throw<ArgumentNullException>();
    }
}
