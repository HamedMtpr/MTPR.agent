using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Agents;
using MTPR.Agent.Core.Abstractions.Coding;
using MTPR.Agent.Core.Builders;
using MTPR.Agent.Core.Executors;
using MTPR.Agent.Core.Formatters;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Parsers;
using MTPR.Agent.Core.Registries;
using MTPR.Agent.Core.Runners;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Validators;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Agents.Runners;

public sealed class AgentRunnerTests : UnitTest
{
    private const string callBlock = "```tool_call\n{\"name\":\"read_file\"}\n```";

    private readonly SpyAgentLogger logger = new();

    [Fact]
    public async Task RunAsync_Should_Succeed_When_ModelAnswersWithoutToolCalls()
    {
        var runner = createRunner(new StubTool("read_file"), respond("Done."));

        var actual = await runner.RunAsync(new AgentTask("task"), CancellationToken.None);

        actual.Status.Should().Be(AgentStatus.Succeeded);
        actual.Summary.Should().Be("Done.");
        actual.Iterations.Should().Be(1);
    }

    [Fact]
    public async Task RunAsync_Should_ExecuteToolsAndContinue_When_ModelRequestsThem()
    {
        var tool = new StubTool("read_file");
        var runner = createRunner(tool, respond(callBlock), respond("Finished."));

        var actual = await runner.RunAsync(new AgentTask("task"), CancellationToken.None);

        actual.Status.Should().Be(AgentStatus.Succeeded);
        actual.Iterations.Should().Be(2);
        tool.ExecutionCount.Should().Be(1);
        logger.Events.Select(e => e.Kind).Should().Contain(AgentEventKind.ToolCompleted);
    }

    [Fact]
    public async Task RunAsync_Should_ReachIterationLimit_When_ModelNeverFinishes()
    {
        var model = new StubLanguageModel(respond(callBlock), respond(callBlock));
        var runner = createRunner(new StubTool("read_file"), model, maxIterations: 2);

        var actual = await runner.RunAsync(new AgentTask("task"), CancellationToken.None);

        actual.Status.Should().Be(AgentStatus.IterationLimitReached);
        actual.Iterations.Should().Be(2);
    }

    [Fact]
    public async Task RunAsync_Should_Fail_When_ToolsFailRepeatedly()
    {
        var runner = createRunner(new FailingTool(), respond(callBlock), respond(callBlock), respond(callBlock));

        var actual = await runner.RunAsync(new AgentTask("task"), CancellationToken.None);

        actual.Status.Should().Be(AgentStatus.Failed);
        actual.Iterations.Should().Be(3);
    }

    [Fact]
    public async Task RunAsync_Should_FeedErrorsBack_When_ToolCallIsMalformed()
    {
        var runner = createRunner(
            new StubTool("read_file"),
            respond("```tool_call\nnope\n```"),
            respond("Fixed."));

        var actual = await runner.RunAsync(new AgentTask("task"), CancellationToken.None);

        actual.Status.Should().Be(AgentStatus.Succeeded);
        logger.Events.Select(e => e.Kind).Should().Contain(AgentEventKind.Warning);
    }

    [Fact]
    public async Task RunAsync_Should_Fail_When_ModelThrows()
    {
        var runner = createRunner(new StubTool("read_file"), new ThrowingLanguageModel());

        var actual = await runner.RunAsync(new AgentTask("task"), CancellationToken.None);

        actual.Status.Should().Be(AgentStatus.Failed);
        actual.Summary.Should().Contain("boom");
    }

    [Theory]
    [InlineData("", FinishReason.Stop)]
    [InlineData("text", FinishReason.ContentFilter)]
    [InlineData("text", FinishReason.Length)]
    public async Task RunAsync_Should_Fail_When_ResponseIsUnusable(string content, FinishReason reason)
    {
        var runner = createRunner(new StubTool("read_file"), new LanguageModelResponse(content, reason, null));

        var actual = await runner.RunAsync(new AgentTask("task"), CancellationToken.None);

        actual.Status.Should().Be(AgentStatus.Failed);
    }

    [Fact]
    public async Task RunAsync_Should_ReturnCancelled_When_TokenIsCancelled()
    {
        var runner = createRunner(new StubTool("read_file"), respond("Done."));
        using var source = new CancellationTokenSource();
        await source.CancelAsync();

        var actual = await runner.RunAsync(new AgentTask("task"), source.Token);

        actual.Status.Should().Be(AgentStatus.Cancelled);
    }

    [Fact]
    public async Task RunAsync_Should_ContinueUntilCriteriaAreMet_When_FinalAnswerIsPremature()
    {
        var criteria = Substitute.For<ICompletionCriteria>();
        criteria.GetUnmetAsync(Arg.Any<CodingSession>(), Arg.Any<CancellationToken>()).Returns(
            Task.FromResult<IReadOnlyList<string>>(["build"]),
            Task.FromResult<IReadOnlyList<string>>([]));
        var model = new StubLanguageModel(respond("Done."), respond("Verified."));
        var runner = createRunner(new StubTool("read_file"), model, criteria: criteria);

        var actual = await runner.RunAsync(new AgentTask("task"), CancellationToken.None);

        actual.Status.Should().Be(AgentStatus.Succeeded);
        actual.Summary.Should().Be("Verified.");
        actual.Iterations.Should().Be(2);
        logger.Events.Select(e => e.Kind).Should().Contain(AgentEventKind.Warning);
    }

    [Fact]
    public async Task RunAsync_Should_ReachIterationLimit_When_CriteriaAreNeverMet()
    {
        var criteria = Substitute.For<ICompletionCriteria>();
        criteria.GetUnmetAsync(Arg.Any<CodingSession>(), Arg.Any<CancellationToken>()).Returns(
            Task.FromResult<IReadOnlyList<string>>(["build"]));
        var model = new StubLanguageModel(respond("Done."), respond("Done again."));
        var runner = createRunner(
            new StubTool("read_file"),
            model,
            maxIterations: 2,
            criteria: criteria);

        var actual = await runner.RunAsync(new AgentTask("task"), CancellationToken.None);

        actual.Status.Should().Be(AgentStatus.IterationLimitReached);
        logger.Events.Count(e => e.Kind == AgentEventKind.Warning).Should().Be(2);
    }

    [Fact]
    public async Task RunAsync_Should_AppendContextToInstructions_When_ContextBuilderProvidesIt()
    {
        var task = new AgentTask("task");
        var model = new StubLanguageModel(respond("Done."));
        var builder = Substitute.For<IContextBuilder>();
        builder.BuildAsync(task, Arg.Any<CancellationToken>()).Returns("Extension context.");
        var runner = createRunner(new StubTool("read_file"), model, contextBuilder: builder);

        var actual = await runner.RunAsync(task, CancellationToken.None);

        var instructions = model.Conversations[0][0];

        actual.Status.Should().Be(AgentStatus.Succeeded);
        instructions.Role.Should().Be(ChatRole.System);
        instructions.Content.Should().Be(
            $"{new SystemPromptBuilder().Build([new StubTool("read_file").Definition])}{Environment.NewLine}{Environment.NewLine}Extension context.");
        model.Conversations[0][1].Should().Be(new ChatMessage(ChatRole.User, "task"));
    }

    [Fact]
    public async Task RunAsync_Should_KeepInstructions_When_ContextBuilderProvidesNothing()
    {
        var model = new StubLanguageModel(respond("Done."));
        var builder = Substitute.For<IContextBuilder>();
        builder.BuildAsync(Arg.Any<IAgentTask>(), Arg.Any<CancellationToken>()).Returns(string.Empty);
        var runner = createRunner(new StubTool("read_file"), model, contextBuilder: builder);

        await runner.RunAsync(new AgentTask("task"), CancellationToken.None);

        model.Conversations[0][0].Content.Should().Be(new SystemPromptBuilder().Build([new StubTool("read_file").Definition]));
    }

    [Fact]
    public async Task RunAsync_Should_BuildContext_AfterTheRunStarted()
    {
        List<AgentEventKind> eventsBeforeContext = [];
        var builder = Substitute.For<IContextBuilder>();
        builder.BuildAsync(Arg.Any<IAgentTask>(), Arg.Any<CancellationToken>()).Returns(_ =>
        {
            eventsBeforeContext.AddRange(logger.Events.Select(e => e.Kind));

            return string.Empty;
        });
        var runner = createRunner(new StubTool("read_file"), new StubLanguageModel(respond("Done.")), contextBuilder: builder);

        await runner.RunAsync(new AgentTask("task"), CancellationToken.None);

        eventsBeforeContext.Should().Equal(AgentEventKind.RunStarted);
        logger.Events[0].Should().Be(new AgentEvent(AgentEventKind.RunStarted, 0, "task"));
    }

    [Fact]
    public async Task RunAsync_Should_ReturnCancelled_When_TokenIsCancelledWhileContextIsBuilt()
    {
        using var source = new CancellationTokenSource();
        var model = new StubLanguageModel(respond("Done."));
        var builder = Substitute.For<IContextBuilder>();
        builder.BuildAsync(Arg.Any<IAgentTask>(), Arg.Any<CancellationToken>()).Returns<Task<string>>(async _ =>
        {
            await source.CancelAsync();
            source.Token.ThrowIfCancellationRequested();

            return "never";
        });
        var runner = createRunner(new StubTool("read_file"), model, contextBuilder: builder);

        var actual = await runner.RunAsync(new AgentTask("task"), source.Token);

        actual.Status.Should().Be(AgentStatus.Cancelled);
        model.RequestCount.Should().Be(0);
    }

    [Fact]
    public async Task RunAsync_Should_PassFailureOfContextBuilderOn()
    {
        var builder = Substitute.For<IContextBuilder>();
        builder.BuildAsync(Arg.Any<IAgentTask>(), Arg.Any<CancellationToken>())
            .Returns<Task<string>>(_ => throw new OperationCanceledException("cancelled by the builder"));
        var runner = createRunner(new StubTool("read_file"), new StubLanguageModel(respond("Done.")), contextBuilder: builder);

        var act = () => runner.RunAsync(new AgentTask("task"), CancellationToken.None);

        await act.Should().ThrowAsync<OperationCanceledException>().WithMessage("cancelled by the builder");
    }

    [Fact]
    public async Task RunAsync_Should_RecordTheOutcome_AfterTheRunCompleted_When_RunJournalIsGiven()
    {
        var task = new AgentTask("task");
        var journal = Substitute.For<IRunJournal>();
        var runner = createRunner(new StubTool("read_file"), new StubLanguageModel(respond("Done.")), runJournal: journal);

        var actual = await runner.RunAsync(task, CancellationToken.None);

        actual.Should().Be(new AgentResult(AgentStatus.Succeeded, "Done.", 1));
        await journal.Received(1).RecordAsync(task, actual, CancellationToken.None);
        logger.Events.TakeLast(2).Should().Equal(
            new AgentEvent(AgentEventKind.RunCompleted, 1, "Succeeded: Done."),
            new AgentEvent(AgentEventKind.MemoryStored, 1, "The outcome of the run was stored in memory."));
    }

    [Fact]
    public async Task RunAsync_Should_KeepTheOutcome_When_RunJournalFails()
    {
        var journal = Substitute.For<IRunJournal>();
        journal.RecordAsync(Arg.Any<IAgentTask>(), Arg.Any<AgentResult>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new IOException("The disk is full.")));
        var runner = createRunner(new StubTool("read_file"), new StubLanguageModel(respond("Done.")), runJournal: journal);

        var actual = await runner.RunAsync(new AgentTask("task"), CancellationToken.None);

        actual.Should().Be(new AgentResult(AgentStatus.Succeeded, "Done.", 1));
        logger.Events[^1].Should().Be(new AgentEvent(
            AgentEventKind.KnowledgeFailed,
            1,
            "The outcome of the run could not be stored in memory: The disk is full."));
        logger.Events.Select(e => e.Kind).Should().NotContain(AgentEventKind.MemoryStored);
    }

    [Fact]
    public async Task RunAsync_Should_RecordACancelledRun_WithATokenThatIsNotCancelled()
    {
        var journal = Substitute.For<IRunJournal>();
        var runner = createRunner(new StubTool("read_file"), new StubLanguageModel(respond("Done.")), runJournal: journal);
        using var source = new CancellationTokenSource();
        await source.CancelAsync();

        var actual = await runner.RunAsync(new AgentTask("task"), source.Token);

        actual.Status.Should().Be(AgentStatus.Cancelled);
        await journal.Received(1).RecordAsync(Arg.Any<IAgentTask>(), actual, CancellationToken.None);
        logger.Events.Select(e => e.Kind).Should().EndWith(AgentEventKind.MemoryStored);
    }

    [Fact]
    public async Task RunAsync_Should_RecordNothing_When_NoRunJournalIsGiven()
    {
        var runner = createRunner(new StubTool("read_file"), respond("Done."));

        await runner.RunAsync(new AgentTask("task"), CancellationToken.None);

        logger.Events.Select(e => e.Kind).Should().EndWith(AgentEventKind.RunCompleted);
    }

    private static LanguageModelResponse respond(string content) =>
        new(content, FinishReason.Stop, new TokenUsage(1, 1));

    private AgentRunner createRunner(ITool tool, params LanguageModelResponse[] responses) =>
        createRunner(tool, new StubLanguageModel(responses));

    private AgentRunner createRunner(ITool tool, ILanguageModel model,
        int maxIterations = 25,
        ICompletionCriteria? criteria = null,
        IContextBuilder? contextBuilder = null,
        IRunJournal? runJournal = null)
    {
        var registry = new ToolRegistry([tool]);
        var executor = new ToolExecutor(registry, new JsonSchemaValidator());

        return new AgentRunner(
            model,
            registry,
            executor,
            new ToolCallParser(),
            new SystemPromptBuilder(),
            new ToolResultFormatter(),
            logger,
            new AgentOptions("m", maxIterations),
            criteria ?? new StubCompletionCriteria(),
            new CodingSession(),
            contextBuilder,
            runJournal);
    }
}
