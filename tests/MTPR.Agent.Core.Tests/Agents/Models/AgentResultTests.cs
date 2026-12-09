using MTPR.Agent.Core.Models.Agents;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Agents.Models;

public sealed class AgentResultTests : UnitTest
{
    [Fact]
    public void Constructor_ShouldExposeStatusAndSummary()
    {
        var actual = new AgentResult(AgentStatus.Succeeded, "Done");

        actual.Status.Should().Be(AgentStatus.Succeeded);
        actual.Summary.Should().Be("Done");
        actual.Iterations.Should().Be(0);
        actual.Report.Should().BeNull();
    }
}
