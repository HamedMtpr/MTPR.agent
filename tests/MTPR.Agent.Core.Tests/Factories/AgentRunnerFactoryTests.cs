using MTPR.Agent.Core.Factories;
using MTPR.Agent.Core.Loggers;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Models.Extensions;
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

    [Fact]
    public async Task RunAsync_Should_OfferToolsAndContextOfExtensions_When_ExtensionsAreGiven()
    {
        var model = new StubLanguageModel(new LanguageModelResponse("Done.", FinishReason.Stop, new TokenUsage(1, 1)));
        var extensions = new StubExtensionCatalog(
            [new StubTool("sample__greet")],
            sections: [new ExtensionContextSection("sample", "Greetings", "Call sample__greet to greet a person.")]);
        var runner = AgentRunnerFactory.CreateForCoding(
            model,
            Root,
            new StubCommandRunner(),
            new CommandAllowListPolicy(["git"]),
            new StubApprovalService(approved: true),
            new NullAgentLogger(),
            new AgentOptions("m", maxIterations: 1),
            extensions);

        await runner.RunAsync(new AgentTask("Greet Ada."), TestContext.Current.CancellationToken);

        var instructions = model.Conversations[0][0].Content;

        instructions.Should().Contain("- sample__greet: Stub tool sample__greet");
        instructions.Should().EndWith($"## sample: Greetings{Environment.NewLine}Call sample__greet to greet a person.");

        // The context of the extensions follows the instructions of the agent and does not replace them.
        instructions.IndexOf("Extension context.", StringComparison.Ordinal)
            .Should().BeGreaterThan(instructions.IndexOf("Coding workflow.", StringComparison.Ordinal));
        extensions.Requests.Should().Equal(new ContextRequest("Greet Ada."));
    }
}
