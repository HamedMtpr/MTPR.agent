using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Coding;
using MTPR.Agent.Core.Builders;
using MTPR.Agent.Core.Exceptions;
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

/// <summary>
/// The loop in the native form of the tool calls: the tools go with every request, the calls come structured, and every result goes back
/// bound to its call. A service that refuses the tools of the first request lets a run of the form <see cref="ToolCallForm.Auto"/> go on
/// with the text protocol.
/// </summary>
public sealed class AgentRunnerNativeToolCallTests : UnitTest
{
    private const string callBlock = "```tool_call\n{\"name\":\"read_file\"}\n```";

    private readonly SpyAgentLogger logger = new();

    [Fact]
    public async Task RunAsync_Should_SendTheTools_AndBindEveryResultToItsCall()
    {
        var tool = new StubTool("read_file");
        var model = new SequencedLanguageModel(
            calling("I'll read it.", new NativeToolCall("call_a", "read_file", """{"path":"README.md"}""")),
            answer("Done."));
        var runner = createRunner(tool, model, ToolCallForm.Native);

        var actual = await runner.RunAsync(new AgentTask("task"), CancellationToken.None);

        actual.Status.Should().Be(AgentStatus.Succeeded);
        actual.Summary.Should().Be("Done.");
        tool.ExecutionCount.Should().Be(1);

        // The instructions leave out the protocol of the text form, the tools go with the request, and the call is the agent's.
        var first = model.Requests[0];
        first.Tools.Should().Equal(tool.Definition);
        first.Purpose.Should().Be(ModelCallPurposes.Agent);
        first.Messages[0].Content.Should().NotContain("tool_call").And.Contain("tool calling of the conversation");
        logger.Events.Should().Contain(e => e.Kind == AgentEventKind.ToolCompleted && e.Message == "read_file (call-1-1): Succeeded");

        var second = model.Requests[1].Messages;
        second[2].Should().BeEquivalentTo(new ChatMessage(ChatRole.Assistant, "I'll read it.")
        {
            ToolCalls = [new NativeToolCall("call_a", "read_file", """{"path":"README.md"}""")],
        });
        second[3].Should().BeEquivalentTo(new ChatMessage(ChatRole.Tool, "Succeeded\nread_file") { ToolCallId = "call_a", ToolName = "read_file" });
    }

    [Fact]
    public async Task RunAsync_Should_AnswerACallThatCannotBeRead_WithoutExecutingIt()
    {
        var tool = new StubTool("read_file");
        var model = new SequencedLanguageModel(
            calling(
                string.Empty,
                new NativeToolCall("call_a", "read_file", "{\"path\":"),
                new NativeToolCall("call_b", "read_file", "[1]"),
                new NativeToolCall("call_c", " ", "{}"),
                new NativeToolCall("call_d", "read_file", "  ")),
            answer("Done."));
        var runner = createRunner(tool, model, ToolCallForm.Native);

        var actual = await runner.RunAsync(new AgentTask("task"), CancellationToken.None);

        // A call without arguments has none to read; the others are answered with what is wrong, and nothing of them runs.
        actual.Status.Should().Be(AgentStatus.Succeeded);
        tool.ExecutionCount.Should().Be(1);

        var results = model.Requests[1].Messages.Where(message => message.Role == ChatRole.Tool).ToList();
        results.Select(result => result.ToolCallId).Should().Equal("call_a", "call_b", "call_c", "call_d");
        results.Select(result => result.IsError).Should().Equal(true, true, true, false);
        results[0].Content.Should().StartWith("Failed\nThe arguments of the call of 'read_file' are not valid JSON, so nothing was executed:");
        results[1].Content.Should().Be(
            "Failed\nThe arguments of the call of 'read_file' are not a JSON object, so nothing was executed. Give them as one JSON object.");
        results[2].Content.Should().Be("Failed\nThe call names no tool, so nothing was executed. Call a tool by its name.");
        logger.Events.Count(e => e.Kind == AgentEventKind.Warning).Should().Be(3);
    }

    [Fact]
    public async Task RunAsync_Should_StopAfterFailures_When_EveryNativeCallFails()
    {
        var model = new SequencedLanguageModel(
            calling(string.Empty, new NativeToolCall("1", "read_file", "{}")),
            calling(string.Empty, new NativeToolCall("2", "read_file", "{}")),
            calling(string.Empty, new NativeToolCall("3", "read_file", "{}")));
        var runner = createRunner(new FailingTool(), model, ToolCallForm.Native);

        var actual = await runner.RunAsync(new AgentTask("task"), CancellationToken.None);

        actual.Status.Should().Be(AgentStatus.Failed);
        actual.Summary.Should().Be("Stopped after 3 consecutive iterations without a successful tool call.");
        model.Requests[1].Messages[^1].IsError.Should().BeTrue();
    }

    [Fact]
    public async Task RunAsync_Should_TellTheModel_When_ItWritesACallAsText()
    {
        var tool = new StubTool("read_file");
        var model = new SequencedLanguageModel(answer(callBlock), answer(callBlock), answer(callBlock));
        var runner = createRunner(tool, model, ToolCallForm.Native);

        var actual = await runner.RunAsync(new AgentTask("task"), CancellationToken.None);

        // In the native form the text of a reply is never read for calls, so the block of the text protocol is a call that cannot be read.
        actual.Status.Should().Be(AgentStatus.Failed);
        tool.ExecutionCount.Should().Be(0);
        model.Requests[1].Messages[^1].Should().Be(new ChatMessage(
            ChatRole.User,
            "The reply holds a block named 'tool_call', which cannot be read as a tool call, so nothing was executed. "
            + "To call a tool, call it through the tool calling of the conversation, not in the text of the reply. A final answer holds no call of a tool."));
        logger.Events.Count(e => e.Kind == AgentEventKind.Warning).Should().Be(3);
    }

    [Fact]
    public async Task RunAsync_Should_RemindOfTheToolCallingOfTheConversation_When_TheAnswerComesTooEarly()
    {
        var criteria = Substitute.For<ICompletionCriteria>();
        criteria.GetUnmetAsync(Arg.Any<CodingSession>(), Arg.Any<CancellationToken>()).Returns(
            Task.FromResult<IReadOnlyList<string>>(["build"]),
            Task.FromResult<IReadOnlyList<string>>([]));
        var model = new SequencedLanguageModel(answer("Done."), answer("Done now."));
        var runner = createRunner(new StubTool("read_file"), model, ToolCallForm.Native, criteria);

        var actual = await runner.RunAsync(new AgentTask("task"), CancellationToken.None);

        actual.Status.Should().Be(AgentStatus.Succeeded);
        model.Requests[1].Messages[^1].Content.Should().EndWith(
            "Call the tools that this needs through the tool calling of the conversation, and give the final answer after them.");
    }

    [Theory]
    [InlineData(" ", FinishReason.Stop, "The language model returned an empty response.")]
    [InlineData("Half an ans", FinishReason.Length, "The response was cut off by the token limit.")]
    public async Task RunAsync_Should_Fail_When_AnAnswerWithoutCallsCannotBeUsed(string content, FinishReason finish, string summary)
    {
        var runner = createRunner(new StubTool("read_file"), new SequencedLanguageModel(new LanguageModelResponse(content, finish, null)), ToolCallForm.Native);

        var actual = await runner.RunAsync(new AgentTask("task"), CancellationToken.None);

        actual.Status.Should().Be(AgentStatus.Failed);
        actual.Summary.Should().Be(summary);
    }

    [Theory]
    [InlineData(ToolCallForm.Native)]
    [InlineData(ToolCallForm.Auto)]
    public async Task RunAsync_Should_RunNoCall_When_TheContentFilterWithheldTheResponse(ToolCallForm form)
    {
        var tool = new StubTool("read_file");
        var model = new SequencedLanguageModel(
            new LanguageModelResponse(string.Empty, FinishReason.ContentFilter, null)
            {
                ToolCalls = [new NativeToolCall("call_a", "read_file", """{"path":"README.md"}""")],
            });
        var runner = createRunner(tool, model, form);

        var actual = await runner.RunAsync(new AgentTask("task"), CancellationToken.None);

        // A service can end a response with its content filter after the calls began. Nothing of what it withheld runs, a call that can be read neither.
        actual.Status.Should().Be(AgentStatus.Failed);
        actual.Summary.Should().Be("The response was withheld by the content filter.");
        tool.ExecutionCount.Should().Be(0);
        model.Requests.Should().ContainSingle();
    }

    [Theory]
    [InlineData("")]
    [InlineData(callBlock)]
    public async Task RunAsync_Should_RunNoCallOfTheText_When_TheContentFilterWithheldTheResponse(string content)
    {
        var tool = new StubTool("read_file");
        var runner = createRunner(tool, new SequencedLanguageModel(new LanguageModelResponse(content, FinishReason.ContentFilter, null)), ToolCallForm.Text);

        var actual = await runner.RunAsync(new AgentTask("task"), CancellationToken.None);

        // Also in the text protocol the filter is the reason that is reported, whatever the response still holds.
        actual.Status.Should().Be(AgentStatus.Failed);
        actual.Summary.Should().Be("The response was withheld by the content filter.");
        tool.ExecutionCount.Should().Be(0);
    }

    [Theory]
    [InlineData(400)]
    [InlineData(422)]
    public async Task RunAsync_Should_GoOnWithTheTextProtocol_When_TheServiceRefusesTheTools(int status)
    {
        var tool = new StubTool("read_file");
        var model = new SequencedLanguageModel(
            new LanguageModelException($"GapGPT request failed with status {status}: tools are not supported.", status),
            answer(callBlock),
            answer("Done."));
        var runner = createRunner(tool, model, ToolCallForm.Auto);

        var actual = await runner.RunAsync(new AgentTask("task"), CancellationToken.None);

        actual.Status.Should().Be(AgentStatus.Succeeded);
        tool.ExecutionCount.Should().Be(1);
        actual.Iterations.Should().Be(2);
        logger.Events.Should().ContainSingle(e => e.Kind == AgentEventKind.NativeToolsRefused).Which.Message.Should().Be(
            $"The service refused the tools of the request: GapGPT request failed with status {status}: tools are not supported."
            + " The run goes on with the text protocol.");

        // The same task goes again, in a conversation whose instructions describe the text protocol, and without tools.
        model.Requests[0].Tools.Should().NotBeEmpty();
        model.Requests[1].Tools.Should().BeEmpty();
        model.Requests[1].Messages[0].Content.Should().Contain("fenced block named tool_call");
        model.Requests[1].Messages.Skip(1).Should().Equal(new ChatMessage(ChatRole.User, "task"));
        model.Requests[2].Tools.Should().BeEmpty();
    }

    [Theory]
    [InlineData(ToolCallForm.Auto, 500)]
    [InlineData(ToolCallForm.Auto, null)]
    [InlineData(ToolCallForm.Native, 400)]
    public async Task RunAsync_Should_Fail_When_TheRefusalIsNoRefusalOfTheTools(ToolCallForm form, int? status)
    {
        var refusal = status is { } code ? new LanguageModelException("refused", code) : new LanguageModelException("refused");
        var runner = createRunner(new StubTool("read_file"), new SequencedLanguageModel(refusal), form);

        var actual = await runner.RunAsync(new AgentTask("task"), CancellationToken.None);

        actual.Status.Should().Be(AgentStatus.Failed);
        actual.Summary.Should().Be("Language model call failed: refused");
        logger.Events.Should().NotContain(e => e.Kind == AgentEventKind.NativeToolsRefused);
    }

    [Fact]
    public async Task RunAsync_Should_NotFallBack_When_TheModelAnsweredAlready()
    {
        // Once the model answered, the service took the tools, and a later refusal is about what the conversation holds.
        var model = new SequencedLanguageModel(
            calling(string.Empty, new NativeToolCall("call_a", "read_file", "{}")),
            new LanguageModelException("refused", 400));
        var runner = createRunner(new StubTool("read_file"), model, ToolCallForm.Auto);

        var actual = await runner.RunAsync(new AgentTask("task"), CancellationToken.None);

        actual.Status.Should().Be(AgentStatus.Failed);
        model.Requests.Should().HaveCount(2);
    }

    [Fact]
    public async Task RunAsync_Should_SendNoTools_InTheTextProtocol()
    {
        var model = new SequencedLanguageModel(answer("Done."));
        var runner = createRunner(new StubTool("read_file"), model, ToolCallForm.Text);

        await runner.RunAsync(new AgentTask("task"), CancellationToken.None);

        model.Requests[0].Tools.Should().BeEmpty();
        model.Requests[0].Purpose.Should().Be(ModelCallPurposes.Agent);
        model.Requests[0].Messages[0].Content.Should().Contain("fenced block named tool_call");
    }

    [Fact]
    public async Task RunAsync_Should_ReadTheTextOfAReply_ForCalls_OnlyInTheTextProtocol()
    {
        var tool = new StubTool("read_file");
        var model = new SequencedLanguageModel(
            calling("```tool_call\n{\"name\":\"read_file\"}\n```", new NativeToolCall("call_a", "read_file", "{}")),
            answer("Done."));
        var runner = createRunner(tool, model, ToolCallForm.Native);

        await runner.RunAsync(new AgentTask("task"), CancellationToken.None);

        // The native calls of a reply run; a block in its text does not run besides them.
        tool.ExecutionCount.Should().Be(1);
    }

    private static LanguageModelResponse answer(string content) => new(content, FinishReason.Stop, null);

    private static LanguageModelResponse calling(string content, params NativeToolCall[] calls) =>
        new(content, FinishReason.ToolCalls, null) { ToolCalls = calls };

    private AgentRunner createRunner(ITool tool, ILanguageModel model, ToolCallForm form, ICompletionCriteria? criteria = null)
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
            new AgentOptions("m", toolCalls: form),
            criteria ?? new StubCompletionCriteria(),
            new CodingSession());
    }
}
