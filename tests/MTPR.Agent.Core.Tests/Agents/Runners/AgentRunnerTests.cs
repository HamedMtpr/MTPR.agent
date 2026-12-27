using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Agents;
using MTPR.Agent.Core.Abstractions.Coding;
using MTPR.Agent.Core.Builders;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Executors;
using MTPR.Agent.Core.Formatters;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Models.Monitoring;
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
    public async Task RunAsync_Should_StartNoFurtherCallOfAnAnswer_When_TheRunWasCancelledDuringACallThatEndedNormally()
    {
        using var source = new CancellationTokenSource();
        var tool = new DelegateTool("read_file", (call, _) =>
        {
            // The tool does not notice that the run is cancelled while it works, and ends normally.
            source.Cancel();

            return Task.FromResult(new ToolResult(call.Id, ToolStatus.Succeeded, "content"));
        });
        var runner = createRunner(tool, respond($"{callBlock}\n{callBlock}"), respond("Done."));

        var actual = await runner.RunAsync(new AgentTask("task"), source.Token);

        // The second call of the answer does not start, and is reported by no event.
        actual.Status.Should().Be(AgentStatus.Cancelled);
        tool.Calls.Should().ContainSingle();
        logger.Events.Where(e => e.Kind is AgentEventKind.ToolStarted or AgentEventKind.ToolCompleted).Select(e => e.Message).Should().Equal(
            "read_file (call-1-1)",
            "read_file (call-1-1): Succeeded");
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
        // The instructions reach the model with line feeds, whatever system built them.
        instructions.Content.Should().Be(
            $"{new SystemPromptBuilder().Build([new StubTool("read_file").Definition], ToolCallForm.Text)}\n\nExtension context.".ReplaceLineEndings("\n"));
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

        model.Conversations[0][0].Content.Should().Be(new SystemPromptBuilder().Build([new StubTool("read_file").Definition], ToolCallForm.Text).ReplaceLineEndings("\n"));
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

    [Fact]
    public async Task RunAsync_Should_Fail_When_TheModelCallDoesNotFinishInTime()
    {
        var runner = createRunner(new StubTool("read_file"), new SequencedLanguageModel(new TaskCanceledException("The request timed out.")));

        var actual = await runner.RunAsync(new AgentTask("task"), CancellationToken.None);

        actual.Should().Be(new AgentResult(AgentStatus.Failed, "Language model call failed: The call did not finish in time.", 1));
    }

    [Fact]
    public async Task RunAsync_Should_Fail_When_TheAnswerOfTheModelCannotBeRead()
    {
        var runner = createRunner(new StubTool("read_file"), new SequencedLanguageModel(new System.Text.Json.JsonException("'<' is an invalid start of a value.")));

        var actual = await runner.RunAsync(new AgentTask("task"), CancellationToken.None);

        actual.Should().Be(new AgentResult(AgentStatus.Failed, "Language model call failed: '<' is an invalid start of a value.", 1));
    }

    [Fact]
    public async Task RunAsync_Should_ReturnCancelled_When_TheRunIsCancelledDuringTheModelCall()
    {
        using var source = new CancellationTokenSource();
        var model = new SequencedLanguageModel((Func<CancellationToken, Task<LanguageModelResponse>>)(async token =>
        {
            await source.CancelAsync();
            token.ThrowIfCancellationRequested();

            return respond("never");
        }));
        var runner = createRunner(new StubTool("read_file"), model);

        var actual = await runner.RunAsync(new AgentTask("task"), source.Token);

        actual.Should().Be(new AgentResult(AgentStatus.Cancelled, "The run was cancelled.", 1));
    }

    [Fact]
    public async Task RunAsync_Should_EndAsStoppedByALimit_When_TheModelCallIsRefused()
    {
        var model = new SequencedLanguageModel(
            respond(callBlock),
            new ResourceLimitException("tokens", "The run reached its limit of 100 tokens: it used 110."));
        var journal = Substitute.For<IRunJournal>();
        var runner = createRunner(new StubTool("read_file"), model, runJournal: journal);

        var actual = await runner.RunAsync(new AgentTask("task"), CancellationToken.None);

        actual.Should().Be(new AgentResult(AgentStatus.ResourceLimitReached, "The run reached its limit of 100 tokens: it used 110.", 2));
        logger.Events.Should().Contain(new AgentEvent(AgentEventKind.LimitReached, 2, "The run reached its limit of 100 tokens: it used 110."));
        logger.Events.Should().Contain(new AgentEvent(AgentEventKind.RunCompleted, 2, "ResourceLimitReached: The run reached its limit of 100 tokens: it used 110."));
        await journal.Received(1).RecordAsync(Arg.Any<IAgentTask>(), actual, CancellationToken.None);
    }

    [Fact]
    public async Task RunAsync_Should_EndAsStoppedByALimit_When_AToolCallIsRefused()
    {
        var executor = Substitute.For<IToolExecutor>();
        executor.ExecuteAsync(Arg.Any<ToolCall>(), Arg.Any<CancellationToken>())
            .Returns<Task<ToolResult>>(_ => throw new ResourceLimitException("tool calls", "The run reached its limit of 5 tool calls: it used 5."));
        var runner = createRunner(new StubTool("read_file"), new StubLanguageModel(respond(callBlock)), executor: executor);

        var actual = await runner.RunAsync(new AgentTask("task"), CancellationToken.None);

        actual.Status.Should().Be(AgentStatus.ResourceLimitReached);
        actual.Summary.Should().Be("The run reached its limit of 5 tool calls: it used 5.");
    }

    [Fact]
    public async Task RunAsync_Should_Fail_AndStillRecordTheOutcome_When_SomethingUnexpectedHappensInTheLoop()
    {
        var criteria = Substitute.For<ICompletionCriteria>();
        criteria.GetUnmetAsync(Arg.Any<CodingSession>(), Arg.Any<CancellationToken>())
            .Returns<Task<IReadOnlyList<string>>>(_ => throw new IOException("The project file cannot be read."));
        var journal = Substitute.For<IRunJournal>();
        var runner = createRunner(new StubTool("read_file"), new StubLanguageModel(respond("Done.")), criteria: criteria, runJournal: journal);

        var actual = await runner.RunAsync(new AgentTask("task"), CancellationToken.None);

        actual.Should().Be(new AgentResult(AgentStatus.Failed, "The run stopped because of an unexpected error: The project file cannot be read.", 1));
        logger.Events.Select(e => e.Kind).Should().Contain(AgentEventKind.RunCompleted);
        await journal.Received(1).RecordAsync(Arg.Any<IAgentTask>(), actual, CancellationToken.None);
    }

    [Fact]
    public async Task RunAsync_Should_Fail_When_AToolCallIsCancelledByAnotherTokenThanTheOneOfTheRun()
    {
        var executor = Substitute.For<IToolExecutor>();
        executor.ExecuteAsync(Arg.Any<ToolCall>(), Arg.Any<CancellationToken>())
            .Returns<Task<ToolResult>>(_ => throw new OperationCanceledException("cancelled by something else"));
        var runner = createRunner(new StubTool("read_file"), new StubLanguageModel(respond(callBlock)), executor: executor);

        var actual = await runner.RunAsync(new AgentTask("task"), CancellationToken.None);

        actual.Should().Be(new AgentResult(AgentStatus.Failed, "The run stopped because of an unexpected error: cancelled by something else", 1));
    }

    [Fact]
    public async Task RunAsync_Should_AttachTheReportOfTheMonitor_AndLogIt()
    {
        var report = createReport();
        var monitor = createMonitor(report);
        var runner = createRunner(new StubTool("read_file"), new StubLanguageModel(respond("Done.")), monitor: monitor);

        var actual = await runner.RunAsync(new AgentTask("task"), CancellationToken.None);

        actual.Should().Be(new AgentResult(AgentStatus.Succeeded, "Done.", 1, report));
        monitor.Received(1).Complete(new AgentResult(AgentStatus.Succeeded, "Done.", 1));
        logger.Events.TakeLast(2).Should().Equal(
            new AgentEvent(AgentEventKind.UsageReported, 1, report.Describe()),
            new AgentEvent(AgentEventKind.RunCompleted, 1, "Succeeded: Done."));
    }

    [Fact]
    public async Task RunAsync_Should_EndAsFailed_When_AnEntryIsMissingOnceTheOutcomeIsStored()
    {
        // Storing the outcome is the last thing that a run does, and what goes wrong there does not change it. A missing entry does.
        var report = createReport();
        var monitor = createMonitor(report);
        var journal = Substitute.For<IRunJournal>();
        journal.When(item => item.RecordAsync(Arg.Any<IAgentTask>(), Arg.Any<AgentResult>(), Arg.Any<CancellationToken>()))
            .Do(_ => monitor.AuditFailure.Returns(new IOException("The disk is full.")));
        var runner = createRunner(new StubTool("read_file"), new StubLanguageModel(respond("Done.")), runJournal: journal, monitor: monitor);

        var actual = await runner.RunAsync(new AgentTask("task"), CancellationToken.None);

        actual.Should().Be(new AgentResult(AgentStatus.Failed, "The run stopped because of an unexpected error: The disk is full.", 1, report));
    }

    [Fact]
    public async Task RunAsync_Should_KeepTheCallsThatWereRefused_ForTheReviewOfTheChanges()
    {
        var session = new CodingSession();
        var executor = Substitute.For<IToolExecutor>();
        executor.ExecuteAsync(Arg.Any<ToolCall>(), Arg.Any<CancellationToken>()).Returns(
            call => new ToolResult(call.Arg<ToolCall>().Id, ToolStatus.Denied, "The permissions do not allow this call.\nThe rule 'deny write access on 'deploy/**'' describes the call."),
            call => new ToolResult(call.Arg<ToolCall>().Id, ToolStatus.Succeeded, "content"),
            call => new ToolResult(call.Arg<ToolCall>().Id, ToolStatus.Failed, "The file does not exist."));
        var refusedCall = "```tool_call\n{\"name\":\"read_file\",\"arguments\":{\n  \"path\": \"deploy/version.txt\",\n  \"content\": \"" + new string('1', 400) + "\"\n}}\n```";
        var model = new StubLanguageModel(respond(refusedCall), respond(callBlock), respond(callBlock), respond("Done."));
        var runner = createRunner(new StubTool("read_file"), model, executor: executor, session: session);

        await runner.RunAsync(new AgentTask("task"), CancellationToken.None);

        // A call that ran is not kept, whether it succeeded or failed. The call that was refused is kept on one line and within a limit.
        var refused = session.RefusedCalls.Should().ContainSingle().Subject;

        refused.Tool.Should().Be("read_file");
        refused.Arguments.Should().StartWith("{ \"path\": \"deploy/version.txt\", \"content\": \"111").And.EndWith("1 [...]").And.HaveLength(306);
        refused.Reason.Should().Be("The permissions do not allow this call. The rule 'deny write access on 'deploy/**'' describes the call.");
    }

    [Fact]
    public async Task RunAsync_Should_EndTheRun_When_TheModelGivesAFinalAnswerAgainAndAgain_WhileTheTaskIsNotComplete()
    {
        // A run with a real model showed it: the reviewer could not complete its review, the model could not change that,
        // and it gave its final answer twenty-eight times, up to the iteration limit. The run now ends after the third one.
        var criteria = Substitute.For<ICompletionCriteria>();
        criteria.GetUnmetAsync(Arg.Any<CodingSession>(), Arg.Any<CancellationToken>()).Returns(
            Task.FromResult<IReadOnlyList<string>>(["The build must pass after the last change.", "The code review is incomplete."]));
        var model = new StubLanguageModel(respond("Done."), respond("It is done."), respond("I cannot do more."), respond("never asked for"));
        var runner = createRunner(new StubTool("read_file"), model, criteria: criteria);

        var actual = await runner.RunAsync(new AgentTask("task"), CancellationToken.None);

        actual.Should().Be(new AgentResult(
            AgentStatus.Failed,
            "Stopped after 3 consecutive iterations without a successful tool call. "
            + "The task is not complete: The build must pass after the last change. The code review is incomplete.",
            3));
        model.RequestCount.Should().Be(3);

        // Every refusal says what is missing and how the work goes on.
        model.Conversations[1][^1].Should().Be(new ChatMessage(
            ChatRole.User,
            "The task is not complete yet. Fix the following before the final answer:\n"
            + "- The build must pass after the last change.\n"
            + "- The code review is incomplete.\n"
            + "Call the tools that this needs, each in a fenced block named tool_call as the instructions describe, and give the final answer after them."));
    }

    [Fact]
    public async Task RunAsync_Should_GoOn_When_AToolCallSucceedsBetweenAnswersThatAreNotAccepted()
    {
        var criteria = Substitute.For<ICompletionCriteria>();
        criteria.GetUnmetAsync(Arg.Any<CodingSession>(), Arg.Any<CancellationToken>()).Returns(
            Task.FromResult<IReadOnlyList<string>>(["build"]),
            Task.FromResult<IReadOnlyList<string>>(["build"]),
            Task.FromResult<IReadOnlyList<string>>(["build"]),
            Task.FromResult<IReadOnlyList<string>>(["build"]),
            Task.FromResult<IReadOnlyList<string>>([]));
        var model = new StubLanguageModel(respond("Done."), respond("Done."), respond(callBlock), respond("Done."), respond("Done."), respond("Verified."));
        var runner = createRunner(new StubTool("read_file"), model, criteria: criteria);

        var actual = await runner.RunAsync(new AgentTask("task"), CancellationToken.None);

        // Two answers that were not accepted, a call that succeeded, and two more: never three iterations in a row without progress.
        actual.Should().Be(new AgentResult(AgentStatus.Succeeded, "Verified.", 6));
    }

    [Fact]
    public async Task RunAsync_Should_CountAnAnswerThatIsNotAccepted_LikeAnIterationWithoutASuccessfulToolCall()
    {
        var criteria = Substitute.For<ICompletionCriteria>();
        criteria.GetUnmetAsync(Arg.Any<CodingSession>(), Arg.Any<CancellationToken>()).Returns(
            Task.FromResult<IReadOnlyList<string>>(["build"]));
        var model = new StubLanguageModel(respond("Done."), respond(callBlock), respond("Done."));
        var runner = createRunner(new FailingTool(), model, criteria: criteria);

        var actual = await runner.RunAsync(new AgentTask("task"), CancellationToken.None);

        actual.Should().Be(new AgentResult(
            AgentStatus.Failed,
            "Stopped after 3 consecutive iterations without a successful tool call. The task is not complete: build",
            3));
    }

    [Fact]
    public async Task RunAsync_Should_TellTheModelThatNothingWasExecuted_When_ItCallsAToolInTheFormOfAnotherProtocol()
    {
        // A run with a real model showed it: the model wrote its calls in the markup of its own tool protocol. The agent took the reply
        // for a final answer and answered with what the task still lacked, which says nothing about the form of a call.
        const string foreign = "<\uff5c\uff5cDSML\uff5c\uff5c calls>\n<\uff5c\uff5cDSML\uff5c\uff5c invoke name=\"read_file\">\n"
            + "<\uff5c\uff5cDSML\uff5c\uff5c parameter name=\"arguments\": { \"path\": \"src\" }\n</\uff5c\uff5cDSML\uff5c\uff5c parameter>\n"
            + "</\uff5c\uff5cDSML\uff5c\uff5c invoke>\n</\uff5c\uff5cDSML\uff5c\uff5c calls>";
        var criteria = Substitute.For<ICompletionCriteria>();
        criteria.GetUnmetAsync(Arg.Any<CodingSession>(), Arg.Any<CancellationToken>()).Returns(Task.FromResult<IReadOnlyList<string>>([]));
        var tool = new StubTool("read_file");
        var model = new StubLanguageModel(respond(foreign), respond(callBlock), respond("Done."));
        var runner = createRunner(tool, model, criteria: criteria);

        var actual = await runner.RunAsync(new AgentTask("task"), CancellationToken.None);

        const string expected = "The reply holds the tool 'read_file' in another form than a tool call, which cannot be read as a tool call, so nothing was executed. "
            + "To call a tool, write a fenced block named tool_call that contains a JSON object with the tool \"name\" and its \"arguments\". "
            + "A final answer holds no call of a tool.";

        // The reply is no final answer: nobody asked whether the task is complete, and the run went on to the call and to the answer.
        actual.Should().Be(new AgentResult(AgentStatus.Succeeded, "Done.", 3));
        await criteria.Received(1).GetUnmetAsync(Arg.Any<CodingSession>(), Arg.Any<CancellationToken>());
        model.Conversations[1][^1].Should().Be(new ChatMessage(ChatRole.User, $"<tool_error>{expected}</tool_error>"));
        logger.Events.Should().Contain(new AgentEvent(AgentEventKind.Warning, 1, expected));
        tool.ExecutionCount.Should().Be(1);
    }

    [Fact]
    public async Task RunAsync_Should_TellTheModelWhichCallDidNotRun_When_ItWritesOneInAnotherFormBesideItsCalls()
    {
        // A conversation with a real model showed it: the model wrote two edits as tool calls and the third one in the markup of its own protocol.
        // The two edits ran, nobody told the model that the third one did not, and the user saw its markup as the words of the model.
        const string reply = "I read both files.\n\n" + callBlock + "\n\n<\uff5c\uff5cDSML\uff5c\uff5c calls>\n"
            + "<\uff5c\uff5cDSML\uff5c\uff5c invoke name=\"read_file\">\n</\uff5c\uff5cDSML\uff5c\uff5c invoke>\n</\uff5c\uff5cDSML\uff5c\uff5c calls>";
        var tool = new StubTool("read_file");
        var model = new StubLanguageModel(respond(reply), respond("Done."));
        var runner = createRunner(tool, model);

        var actual = await runner.RunAsync(new AgentTask("task"), CancellationToken.None);

        const string expected = "The reply also holds the tool 'read_file' in another form than a tool call, which cannot be read as a tool call, so that call was not executed. "
            + "To call a tool, write a fenced block named tool_call that contains a JSON object with the tool \"name\" and its \"arguments\".";

        actual.Should().Be(new AgentResult(AgentStatus.Succeeded, "Done.", 2));
        tool.ExecutionCount.Should().Be(1);
        model.Conversations[1][^1].Content.Should().StartWith("<tool_result id=\"call-1-1\" status=\"Succeeded\">").And.EndWith($"<tool_error>{expected}</tool_error>");
        logger.Events.Should().Contain(new AgentEvent(AgentEventKind.Warning, 1, expected));
        logger.Events.Should().Contain(new AgentEvent(AgentEventKind.ModelCommented, 1, "I read both files."));
    }

    [Fact]
    public async Task RunAsync_Should_TellTheModelOfEachCallThatDidNotRun_When_OneCannotBeReadAndAnotherHasAnotherForm()
    {
        const string reply = callBlock + "\n\n```tool_call\n[]\n```\n\n<\uff5c\uff5cDSML\uff5c\uff5c calls>\n"
            + "<\uff5c\uff5cDSML\uff5c\uff5c invoke name=\"read_file\">\n</\uff5c\uff5cDSML\uff5c\uff5c invoke>\n</\uff5c\uff5cDSML\uff5c\uff5c calls>";
        const string unreadable = "Tool call must be a JSON object with a string 'name'.";
        const string foreign = "The reply also holds the tool 'read_file' in another form than a tool call";
        var tool = new StubTool("read_file");
        var model = new StubLanguageModel(respond(reply), respond("Done."));
        var runner = createRunner(tool, model);

        await runner.RunAsync(new AgentTask("task"), CancellationToken.None);

        tool.ExecutionCount.Should().Be(1);
        model.Conversations[1][^1].Content.Should().Contain($"<tool_error>{unreadable}</tool_error>").And.Contain($"<tool_error>{foreign}");
        logger.Events.Where(item => item.Kind == AgentEventKind.Warning).Select(item => item.Message).Should().SatisfyRespectively(
            first => first.Should().Be(unreadable),
            second => second.Should().StartWith(foreign));
    }

    [Fact]
    public async Task RunAsync_Should_EndTheRun_When_TheModelKeepsCallingToolsInAnotherForm()
    {
        const string foreign = "```json\n{ \"name\": \"read_file\", \"arguments\": { \"path\": \"README.md\" } }\n```";
        var model = new StubLanguageModel(respond(foreign), respond(foreign), respond(foreign));
        var runner = createRunner(new StubTool("read_file"), model);

        var actual = await runner.RunAsync(new AgentTask("task"), CancellationToken.None);

        actual.Should().Be(new AgentResult(AgentStatus.Failed, "Stopped after 3 consecutive iterations without a successful tool call.", 3));
    }

    private static LanguageModelResponse respond(string content) =>
        new(content, FinishReason.Stop, new TokenUsage(1, 1));

    private static RunReport createReport() =>
        new(
            TimeSpan.FromSeconds(3),
            1,
            0,
            TimeSpan.FromSeconds(2),
            10,
            5,
            0.5m,
            "USD",
            0,
            TimeSpan.Zero,
            0,
            TimeSpan.Zero,
            [new ModelUsage("m", 1, 10, 5, false, 0.5m)],
            []);

    private static IRunMonitor createMonitor(RunReport report)
    {
        var monitor = Substitute.For<IRunMonitor>();

        monitor.Complete(Arg.Any<AgentResult>()).Returns(report);

        return monitor;
    }

    private AgentRunner createRunner(ITool tool, params LanguageModelResponse[] responses) =>
        createRunner(tool, new StubLanguageModel(responses));

    private AgentRunner createRunner(ITool tool, ILanguageModel model,
        int maxIterations = 25,
        ICompletionCriteria? criteria = null,
        IContextBuilder? contextBuilder = null,
        IRunJournal? runJournal = null,
        IToolExecutor? executor = null,
        IRunMonitor? monitor = null,
        CodingSession? session = null)
    {
        var registry = new ToolRegistry([tool]);

        return new AgentRunner(
            model,
            registry,
            executor ?? new ToolExecutor(registry, new JsonSchemaValidator()),
            new ToolCallParser(),
            new SystemPromptBuilder(),
            new ToolResultFormatter(),
            logger,
            new AgentOptions("m", maxIterations),
            criteria ?? new StubCompletionCriteria(),
            session ?? new CodingSession(),
            contextBuilder,
            runJournal,
            monitor: monitor);
    }
}
