using MTPR.Agent.Core.Factories;
using MTPR.Agent.Core.Loggers;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Policies;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tests.Tools;

namespace MTPR.Agent.Core.Tests.Factories;

public sealed class AgentRunnerFactoryTests : WorkspaceTestBase
{
    [Fact]
    public async Task RunAsync_Should_RejectFinalAnswer_When_ChangesWereNotVerified()
    {
        var model = new StubLanguageModel(
            new("Done.", FinishReason.Stop, new TokenUsage(1, 1)),
            new("Still done.", FinishReason.Stop, new TokenUsage(1, 1)));
        var runner = AgentRunnerFactory.CreateForCoding(
            model,
            Root,
            new StubCommandRunner(),
            new CommandAllowListPolicy(["git"]),
            new StubApprovalService(approved: true),
            new NullAgentLogger(),
            new AgentOptions("m", maxIterations: 2));

        var actual = await runner.RunAsync(new AgentTask("task"), TestContext.Current.CancellationToken);

        actual.Status.Should().Be(AgentStatus.IterationLimitReached);
    }
}
