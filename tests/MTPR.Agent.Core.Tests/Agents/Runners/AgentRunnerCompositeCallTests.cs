using MTPR.Agent.Core.Abstractions;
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
using MTPR.Agent.Core.Tools;
using MTPR.Agent.Core.Validators;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Agents.Runners;

/// <summary>
/// A call of a composite tool runs its steps as the runner runs every call: each one through the executor, reported as events,
/// and recorded for the reviewer when it is refused. The steps carry the identifier of the composite call as their parent.
/// </summary>
public sealed class AgentRunnerCompositeCallTests : UnitTest
{
    private const string verifyCall = "```tool_call\n{\"name\":\"verify\"}\n```";

    private readonly SpyAgentLogger logger = new();
    private readonly CodingSession session = new();
    private readonly List<ToolCall> stepCalls = [];

    [Theory]
    [InlineData(ToolCallForm.Text)]
    [InlineData(ToolCallForm.Native)]
    public async Task RunAsync_Should_RunTheStepsOfACompositeCall_AsCallsOfTheirOwn(ToolCallForm form)
    {
        var composite = new StubCompositeTool("verify", "build", "test");
        var model = new SequencedLanguageModel(
            form == ToolCallForm.Text
                ? new LanguageModelResponse(verifyCall, FinishReason.Stop, null)
                : new LanguageModelResponse(string.Empty, FinishReason.ToolCalls, null) { ToolCalls = [new NativeToolCall("native", "verify", "{}")] },
            new LanguageModelResponse("Done.", FinishReason.Stop, null));
        var runner = createRunner(model, form, composite, [step("build"), step("test")]);

        var actual = await runner.RunAsync(new AgentTask("task"), CancellationToken.None);

        actual.Status.Should().Be(AgentStatus.Succeeded);

        // Every step is reported in the iteration of the composite call, between its start and its end.
        logger.Events.Where(e => e.Kind is AgentEventKind.ToolStarted or AgentEventKind.ToolCompleted).Select(e => (e.Iteration, e.Message)).Should().Equal(
            (1, "verify (call-1-1)"),
            (1, "build (call-1-1.1)"),
            (1, "build (call-1-1.1): Succeeded"),
            (1, "test (call-1-1.2)"),
            (1, "test (call-1-1.2): Succeeded"),
            (1, "verify (call-1-1): Succeeded"));

        // The steps name their parent, and only the composite call gets the dispatcher of its steps.
        stepCalls.Select(call => (call.Id, call.ParentId, call.Steps)).Should().Equal(("call-1-1.1", "call-1-1", null), ("call-1-1.2", "call-1-1", null));
        composite.Calls.Should().ContainSingle().Which.Steps.Should().NotBeNull();
        composite.Calls[0].ParentId.Should().BeNull();
    }

    [Fact]
    public async Task RunAsync_Should_RecordARefusedStep_ForTheReviewer_AndNotItsParent()
    {
        var model = new SequencedLanguageModel(
            new LanguageModelResponse(verifyCall, FinishReason.Stop, null),
            new LanguageModelResponse("Done.", FinishReason.Stop, null));
        var runner = createRunner(model, ToolCallForm.Text, new StubCompositeTool("verify", "build", "test"), [step("build"), step("test")], refused: "test");

        await runner.RunAsync(new AgentTask("task"), CancellationToken.None);

        // That the composite call was allowed did not allow its step. The reviewer learns what was refused, and the model why the call failed.
        session.RefusedCalls.Should().Equal(new RefusedCall("test", "{}", "The permissions do not allow test."));
        logger.Events.Should().Contain(e => e.Kind == AgentEventKind.ToolCompleted && e.Message == "test (call-1-1.2): Denied");
        logger.Events.Should().Contain(e => e.Kind == AgentEventKind.ToolCompleted && e.Message == "verify (call-1-1): Failed");
        model.Requests[1].Messages[^1].Content.Should().Contain("test ended as Denied.");
    }

    [Fact]
    public async Task RunAsync_Should_EndAsCancelled_When_AStepIsCancelled()
    {
        using var cancellation = new CancellationTokenSource();
        var model = new SequencedLanguageModel(new LanguageModelResponse(verifyCall, FinishReason.Stop, null));
        var cancelling = new DelegateTool("test", (call, token) =>
        {
            cancellation.Cancel();
            token.ThrowIfCancellationRequested();

            return Task.FromResult(new ToolResult(call.Id, ToolStatus.Succeeded, "test"));
        });
        var runner = createRunner(model, ToolCallForm.Text, new StubCompositeTool("verify", "build", "test"), [step("build"), cancelling]);

        var actual = await runner.RunAsync(new AgentTask("task"), cancellation.Token);

        actual.Status.Should().Be(AgentStatus.Cancelled);
        logger.Events.Should().NotContain(e => e.Kind == AgentEventKind.ToolCompleted && e.Message.StartsWith("verify", StringComparison.Ordinal));
    }

    [Fact]
    public async Task RunAsync_Should_StartNoFurtherStep_When_TheRunWasCancelledDuringAStepThatEndedNormally()
    {
        using var cancellation = new CancellationTokenSource();
        var model = new SequencedLanguageModel(new LanguageModelResponse(verifyCall, FinishReason.Stop, null));
        var swallowing = new DelegateTool("build", (call, _) =>
        {
            // The step does not notice that the run is cancelled while it works, and ends normally.
            cancellation.Cancel();

            return Task.FromResult(new ToolResult(call.Id, ToolStatus.Succeeded, "build"));
        });
        var runner = createRunner(model, ToolCallForm.Text, new StubCompositeTool("verify", "build", "test"), [swallowing, step("test")]);

        var actual = await runner.RunAsync(new AgentTask("task"), cancellation.Token);

        actual.Status.Should().Be(AgentStatus.Cancelled);
        stepCalls.Should().BeEmpty();
        logger.Events.Where(e => e.Kind is AgentEventKind.ToolStarted or AgentEventKind.ToolCompleted).Select(e => e.Message).Should().Equal(
            "verify (call-1-1)",
            "build (call-1-1.1)",
            "build (call-1-1.1): Succeeded");
    }

    [Fact]
    public async Task RunAsync_Should_EndAsCancelled_When_TheLastStepOfAVerificationEndsNormallyAfterTheRunWasCancelled()
    {
        using var cancellation = new CancellationTokenSource();
        var model = new SequencedLanguageModel(
            new LanguageModelResponse("```tool_call\n{\"name\":\"verify_change\"}\n```", FinishReason.Stop, null),
            new LanguageModelResponse("Done.", FinishReason.Stop, null));
        ITool[] steps =
        [
            evidence("build_project", () => session.RecordBuild(true)),
            evidence("run_tests", () => session.RecordTests(true, 3)),
            evidence("review_code", () =>
            {
                // The review ends normally and leaves its report, although the run is cancelled while it works.
                session.SetReview(new([], "No issue."));
                cancellation.Cancel();
            }),
        ];
        var runner = createRunner(model, ToolCallForm.Text, new VerifyChangeTool(session), steps);

        var actual = await runner.RunAsync(new AgentTask("task"), cancellation.Token);

        // Every step left its evidence, and the verification still claims nothing: its call does not complete, and the run ends as cancelled.
        actual.Status.Should().Be(AgentStatus.Cancelled);
        logger.Events.Where(e => e.Kind == AgentEventKind.ToolCompleted).Select(e => e.Message).Should().Equal(
            "build_project (call-1-1.1): Succeeded",
            "run_tests (call-1-1.2): Succeeded",
            "review_code (call-1-1.3): Succeeded");
        model.Requests.Should().ContainSingle();
    }

    [Theory]
    [InlineData("test")]
    [InlineData("verify")]
    public async Task RunAsync_Should_FailACompositeCall_When_ItDispatchesACallThatIsNoStepOfIt(string undeclared)
    {
        // The tool declares the build as its only step. What it dispatches beside it is another registered tool, or the composite tool itself.
        var composite = new StubCompositeTool("verify", "build") { Dispatched = ["build", undeclared] };
        var model = new SequencedLanguageModel(
            new LanguageModelResponse(verifyCall, FinishReason.Stop, null),
            new LanguageModelResponse("Done.", FinishReason.Stop, null));
        var runner = createRunner(model, ToolCallForm.Text, composite, [step("build"), step("test")]);

        await runner.RunAsync(new AgentTask("task"), CancellationToken.None);

        // The declared step ran. The other call ran nothing and was reported by no event, and the composite call failed with the reason.
        stepCalls.Select(call => call.Id).Should().Equal("call-1-1.1");
        composite.Calls.Should().ContainSingle();
        logger.Events.Where(e => e.Kind is AgentEventKind.ToolStarted or AgentEventKind.ToolCompleted).Select(e => e.Message).Should().Equal(
            "verify (call-1-1)",
            "build (call-1-1.1)",
            "build (call-1-1.1): Succeeded",
            "verify (call-1-1): Failed");
        model.Requests[1].Messages[^1].Content.Should().Contain(
            $"The composite tool 'verify' dispatched '{undeclared}', which is not one of its steps: build.");
    }

    private DelegateTool step(string name) =>
        new(name, (call, _) =>
        {
            stepCalls.Add(call);

            return Task.FromResult(new ToolResult(call.Id, ToolStatus.Succeeded, name));
        });

    private static DelegateTool evidence(string name, Action leave) =>
        new(name, (call, _) =>
        {
            leave();

            return Task.FromResult(new ToolResult(call.Id, ToolStatus.Succeeded, name));
        });

    private AgentRunner createRunner(ILanguageModel model, ToolCallForm form, ITool composite, ITool[] steps, string? refused = null)
    {
        var registry = new ToolRegistry([composite, .. steps]);
        IToolExecutor executor = new ToolExecutor(registry, new JsonSchemaValidator());

        return new AgentRunner(
            model,
            registry,
            refused is null ? executor : new RefusingExecutor(executor, refused),
            new ToolCallParser(),
            new SystemPromptBuilder(),
            new ToolResultFormatter(),
            logger,
            new AgentOptions("m", toolCalls: form),
            new StubCompletionCriteria(),
            session);
    }

    /// <summary>
    /// Refuses the calls of one tool, as the permissions of a host do.
    /// </summary>
    private sealed class RefusingExecutor(IToolExecutor inner, string refused) : IToolExecutor
    {
        public Task<ToolResult> ExecuteAsync(ToolCall call, CancellationToken cancellationToken) =>
            call.Name == refused
                ? Task.FromResult(new ToolResult(call.Id, ToolStatus.Denied, $"The permissions do not allow {call.Name}."))
                : inner.ExecuteAsync(call, cancellationToken);
    }
}
