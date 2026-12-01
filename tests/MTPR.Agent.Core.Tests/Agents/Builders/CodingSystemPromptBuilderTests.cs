using MTPR.Agent.Core.Abstractions.Agents;
using MTPR.Agent.Core.Builders;
using MTPR.Agent.Core.Models;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Agents.Builders;

public sealed class CodingSystemPromptBuilderTests : UnitTest
{
    [Fact]
    public void Build_Should_AppendWorkflow_To_InnerPrompt()
    {
        var inner = Substitute.For<ISystemPromptBuilder>();
        inner.Build(Arg.Any<IReadOnlyList<ToolDefinition>>()).Returns("BASE");

        var actual = new CodingSystemPromptBuilder(inner).Build([]);

        actual.Should().StartWith("BASE");
        actual.Should().Contain("Coding workflow").And.Contain("complete_task");
    }
}
