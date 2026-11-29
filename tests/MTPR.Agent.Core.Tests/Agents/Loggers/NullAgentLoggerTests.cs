using MTPR.Agent.Core.Loggers;
using MTPR.Agent.Core.Models.Agents;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Agents.Loggers;

public sealed class NullAgentLoggerTests : UnitTest
{
    [Fact]
    public void Log_Should_NotThrow_When_EventIsLogged()
    {
        var agentEvent = new AgentEvent(AgentEventKind.RunStarted, 1, "message");

        var act = () => NullAgentLogger.Instance.Log(agentEvent);

        act.Should().NotThrow();
    }
}
