using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Agents;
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

public sealed class AgentRunnerLongRunTests : UnitTest
{
    private const string callBlock = "```tool_call\n{\"name\":\"read_file\"}\n```";

    private readonly SpyAgentLogger logger = new();
    private readonly AgentTask task = new("task");

    [Fact]
    public async Task RunAsync_Should_SaveTheStateAfterEveryIterationAndAtTheEnd_When_CheckpointerIsGiven()
    {
        var checkpointer = new RecordingCheckpointer();
        var runner = createRunner(new StubTool("read_file"), new StubLanguageModel(respond(callBlock), respond(callBlock), respond("Done.")), checkpointer: checkpointer);

        var actual = await runner.RunAsync(task, CancellationToken.None);

        checkpointer.Saves.Should().Equal(
            (task, null, 1),
            (task, null, 2),
            (task, actual, 3));
        checkpointer.Tokens.Should().AllBeEquivalentTo(CancellationToken.None);
        logger.Events.TakeLast(2).Should().Equal(
            new AgentEvent(AgentEventKind.RunCompleted, 3, "Succeeded: Done."),
            new AgentEvent(AgentEventKind.CheckpointSaved, 3, "The state of the task was saved."));
        logger.Events.Count(e => e.Kind == AgentEventKind.CheckpointSaved).Should().Be(1);
    }

    [Fact]
    public async Task RunAsync_Should_SaveTheStateBeforeTheOutcomeIsRemembered()
    {
        var journal = Substitute.For<IRunJournal>();
        var runner = createRunner(new StubTool("read_file"), new StubLanguageModel(respond("Done.")), checkpointer: new RecordingCheckpointer(), runJournal: journal);

        await runner.RunAsync(task, CancellationToken.None);

        logger.Events.Select(e => e.Kind).Should().EndWith([AgentEventKind.RunCompleted, AgentEventKind.CheckpointSaved, AgentEventKind.MemoryStored]);
    }

    [Fact]
    public async Task RunAsync_Should_SaveTheStateOfARunThatReachedItsLimit()
    {
        var checkpointer = new RecordingCheckpointer();
        var runner = createRunner(new StubTool("read_file"), new StubLanguageModel(respond(callBlock), respond(callBlock)), maxIterations: 2, checkpointer: checkpointer);

        var actual = await runner.RunAsync(task, CancellationToken.None);

        actual.Status.Should().Be(AgentStatus.IterationLimitReached);
        checkpointer.Saves.Should().Equal((task, null, 1), (task, null, 2), (task, actual, 2));
    }

    [Fact]
    public async Task RunAsync_Should_SaveTheStateOfACancelledRun_WithATokenThatIsNotCancelled()
    {
        var checkpointer = new RecordingCheckpointer();
        var runner = createRunner(new StubTool("read_file"), new StubLanguageModel(respond("Done.")), checkpointer: checkpointer);
        using var source = new CancellationTokenSource();
        await source.CancelAsync();

        var actual = await runner.RunAsync(task, source.Token);

        actual.Status.Should().Be(AgentStatus.Cancelled);
        checkpointer.Saves.Should().Equal((task, actual, 0));
        checkpointer.Tokens.Should().Equal(CancellationToken.None);
    }

    [Fact]
    public async Task RunAsync_Should_KeepWorkingAndKeepTheOutcome_When_TheStateCannotBeSaved()
    {
        var checkpointer = new RecordingCheckpointer(new IOException("The disk is full."));
        var runner = createRunner(new StubTool("read_file"), new StubLanguageModel(respond(callBlock), respond("Done.")), checkpointer: checkpointer);

        var actual = await runner.RunAsync(task, CancellationToken.None);

        actual.Should().Be(new AgentResult(AgentStatus.Succeeded, "Done.", 2));
        logger.Events.Where(e => e.Kind == AgentEventKind.CheckpointFailed).Should().Equal(
            new AgentEvent(AgentEventKind.CheckpointFailed, 1, "The state of the task could not be saved: The disk is full."),
            new AgentEvent(AgentEventKind.CheckpointFailed, 2, "The state of the task could not be saved: The disk is full."));
        logger.Events.Select(e => e.Kind).Should().NotContain(AgentEventKind.CheckpointSaved);
    }

    [Fact]
    public async Task RunAsync_Should_SaveNothing_When_NoCheckpointerIsGiven()
    {
        var runner = createRunner(new StubTool("read_file"), new StubLanguageModel(respond(callBlock), respond("Done.")));

        await runner.RunAsync(task, CancellationToken.None);

        logger.Events.Select(e => e.Kind).Should().NotContain([AgentEventKind.CheckpointSaved, AgentEventKind.CheckpointFailed]);
    }

    [Fact]
    public async Task RunAsync_Should_ShortenEarlierMessages_When_TheConversationExceedsItsLimit()
    {
        var output = new string('x', 2_000);
        var tool = new DelegateTool("read_file", (call, _) => Task.FromResult(new ToolResult(call.Id, ToolStatus.Succeeded, output)));
        var model = new StubLanguageModel(respond(callBlock), respond(callBlock), respond(callBlock), respond("Done."));
        var runner = createRunner(tool, model, maxConversationCharacters: 3_000);

        var actual = await runner.RunAsync(task, CancellationToken.None);

        actual.Status.Should().Be(AgentStatus.Succeeded);

        // The third request still has every message in full: only the latest messages exist besides the task.
        model.Conversations[2].Should().OnlyContain(message => !message.Content.Contains("were removed", StringComparison.Ordinal));

        // The fourth request: instructions, task, call, result, call, result, call, result. The first result is the only old long message.
        var last = model.Conversations[3];

        last.Should().HaveCount(8);
        last[1].Content.Should().Be("task");
        last[2].Content.Should().Be(callBlock);
        last[3].Content.Length.Should().BeLessThan(600);
        last[3].Content.Should().EndWith("Use a tool again when what they said is needed.]");
        last[5].Content.Should().Contain(output);
        last[7].Content.Should().Contain(output);
        logger.Events.Where(e => e.Kind == AgentEventKind.ConversationCompacted).Should().Equal(
            new AgentEvent(AgentEventKind.ConversationCompacted, 4, "1 earlier message(s) were shortened to keep the conversation within 3000 characters."));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(1_000_000)]
    public async Task RunAsync_Should_KeepEveryMessage_When_TheConversationHasNoLimitOrIsWithinIt(int? limit)
    {
        var output = new string('x', 2_000);
        var tool = new DelegateTool("read_file", (call, _) => Task.FromResult(new ToolResult(call.Id, ToolStatus.Succeeded, output)));
        var model = new StubLanguageModel(respond(callBlock), respond(callBlock), respond(callBlock), respond("Done."));
        var runner = createRunner(tool, model, maxConversationCharacters: limit);

        await runner.RunAsync(task, CancellationToken.None);

        model.Conversations[3].Where(message => message.Content.Contains(output, StringComparison.Ordinal)).Should().HaveCount(3);
        logger.Events.Select(e => e.Kind).Should().NotContain(AgentEventKind.ConversationCompacted);
    }

    private static LanguageModelResponse respond(string content) =>
        new(content, FinishReason.Stop, new TokenUsage(1, 1));

    private AgentRunner createRunner(
        ITool tool,
        ILanguageModel model,
        int maxIterations = 25,
        int? maxConversationCharacters = null,
        IRunCheckpointer? checkpointer = null,
        IRunJournal? runJournal = null)
    {
        var registry = new ToolRegistry([tool]);

        return new AgentRunner(
            model,
            registry,
            new ToolExecutor(registry, new JsonSchemaValidator()),
            new ToolCallParser(),
            new SystemPromptBuilder(),
            new ToolResultFormatter(),
            logger,
            new AgentOptions("m", maxIterations, maxConversationCharacters: maxConversationCharacters),
            new StubCompletionCriteria(),
            new CodingSession(),
            runJournal: runJournal,
            checkpointer: checkpointer);
    }

    private sealed class RecordingCheckpointer(Exception? failure = null) : IRunCheckpointer
    {
        public List<(IAgentTask Task, AgentResult? Result, int Iteration)> Saves { get; } = [];

        public List<CancellationToken> Tokens { get; } = [];

        public Task SaveAsync(IAgentTask task, AgentResult? result, int iteration, CancellationToken cancellationToken)
        {
            Saves.Add((task, result, iteration));
            Tokens.Add(cancellationToken);

            return failure is null ? Task.CompletedTask : Task.FromException(failure);
        }
    }
}
