using MTPR.Agent.Core.Builders;
using MTPR.Agent.Core.Models;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Agents.Builders;

public sealed class SystemPromptBuilderTests : UnitTest
{
    [Fact]
    public void Build_Should_ListToolsAndExplainProtocol()
    {
        var tools = new[] { new ToolDefinition("read_file", "Reads a file", JsonTestData.Parse("{}")) };

        var actual = new SystemPromptBuilder().Build(tools);

        actual.Should().Contain("tool_call");
        actual.Should().Contain("- read_file: Reads a file");
    }
}
