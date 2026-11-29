using MTPR.Agent.Core.Formatters;
using MTPR.Agent.Core.Models;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Agents.Formatters;

public sealed class ToolResultFormatterTests : UnitTest
{
    [Fact]
    public void Format_Should_RenderResultsAndErrors()
    {
        var results = new[] { new ToolResult("c-1", ToolStatus.Succeeded, "content") };

        var actual = new ToolResultFormatter().Format(results, ["bad block"]);

        actual.Should().Contain("<tool_result id=\"c-1\" status=\"Succeeded\">");
        actual.Should().Contain("content");
        actual.Should().Contain("<tool_error>bad block</tool_error>");
    }
}
