using MTPR.Agent.Core.Abstractions;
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

    private static LanguageModelResponse respond(string content) =>
        new(content, FinishReason.Stop, new TokenUsage(1, 1));

    private AgentRunner createRunner(ITool tool, params LanguageModelResponse[] responses) =>
        createRunner(tool, new StubLanguageModel(responses));

    private AgentRunner createRunner(ITool tool, ILanguageModel model,
        int maxIterations = 25,
        ICompletionCriteria? criteria = null)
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
            new CodingSession());
    }
}
