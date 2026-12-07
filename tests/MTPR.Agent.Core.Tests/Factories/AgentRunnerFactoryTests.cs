using MTPR.Agent.Core.Abstractions.Agents;
using MTPR.Agent.Core.Abstractions.Extensions;
using MTPR.Agent.Core.Abstractions.Knowledge;
using MTPR.Agent.Core.Factories;
using MTPR.Agent.Core.Knowledge;
using MTPR.Agent.Core.Loggers;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Models.Extensions;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Policies;
using MTPR.Agent.Core.Runners;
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

    [Fact]
    public async Task RunAsync_Should_OfferToolsAndContextOfKnowledge_InFrontOfTheContextOfExtensions()
    {
        var task = new AgentTask("Greet Ada.");
        var model = new StubLanguageModel(new LanguageModelResponse("Done.", FinishReason.Stop, new TokenUsage(1, 1)));
        var journal = Substitute.For<IRunJournal>();
        var extensions = new StubExtensionCatalog(
            [new StubTool("sample__greet")],
            sections: [new ExtensionContextSection("sample", "Greetings", "Call sample__greet to greet a person.")]);
        var runner = createRunner(model, extensions, knowledgeWith("Workspace knowledge. The workspace has one project.", journal));

        var actual = await runner.RunAsync(task, TestContext.Current.CancellationToken);

        var instructions = model.Conversations[0][0].Content;

        // The tools of the knowledge follow the coding tools and precede the tools of the extensions.
        instructions.IndexOf("- complete_task:", StringComparison.Ordinal)
            .Should().BeLessThan(instructions.IndexOf("- find_symbols: Stub tool find_symbols", StringComparison.Ordinal));
        instructions.IndexOf("- find_symbols: Stub tool find_symbols", StringComparison.Ordinal)
            .Should().BeLessThan(instructions.IndexOf("- sample__greet: Stub tool sample__greet", StringComparison.Ordinal));

        // The knowledge follows the instructions of the agent, and the context of the extensions stays at the end.
        instructions.IndexOf("Coding workflow.", StringComparison.Ordinal)
            .Should().BeLessThan(instructions.IndexOf("Workspace knowledge.", StringComparison.Ordinal));
        instructions.IndexOf("Workspace knowledge.", StringComparison.Ordinal)
            .Should().BeLessThan(instructions.IndexOf("Extension context.", StringComparison.Ordinal));
        instructions.Should().Contain(
            $"The workspace has one project.{Environment.NewLine}{Environment.NewLine}Extension context.");
        instructions.Should().EndWith($"## sample: Greetings{Environment.NewLine}Call sample__greet to greet a person.");
        await journal.Received(1).RecordAsync(task, actual, CancellationToken.None);
    }

    [Fact]
    public async Task RunAsync_Should_AddContextOfKnowledge_When_NoExtensionsAreGiven()
    {
        var model = new StubLanguageModel(new LanguageModelResponse("Done.", FinishReason.Stop, new TokenUsage(1, 1)));
        var runner = createRunner(model, extensions: null, knowledgeWith("Workspace knowledge. The workspace has one project.", journal: null));

        await runner.RunAsync(new AgentTask("task"), TestContext.Current.CancellationToken);

        var instructions = model.Conversations[0][0].Content;

        instructions.Should().Contain("- find_symbols: Stub tool find_symbols");
        instructions.Should().Contain("Coding workflow.");
        instructions.Should().EndWith($"{Environment.NewLine}{Environment.NewLine}Workspace knowledge. The workspace has one project.");
    }

    private static WorkspaceKnowledge knowledgeWith(string context, IRunJournal? journal)
    {
        var contextBuilder = Substitute.For<IContextBuilder>();

        contextBuilder.BuildAsync(Arg.Any<IAgentTask>(), Arg.Any<CancellationToken>()).Returns(context);

        return new([new StubTool("find_symbols")], contextBuilder, journal);
    }

    private AgentRunner createRunner(StubLanguageModel model, IExtensionCatalog? extensions, IWorkspaceKnowledge? knowledge) =>
        AgentRunnerFactory.CreateForCoding(
            model,
            Root,
            new StubCommandRunner(),
            new CommandAllowListPolicy(["git"]),
            new StubApprovalService(approved: true),
            new NullAgentLogger(),
            new AgentOptions("m", maxIterations: 1),
            extensions,
            knowledge);
}
