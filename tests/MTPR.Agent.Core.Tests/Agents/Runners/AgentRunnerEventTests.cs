using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Coding;
using MTPR.Agent.Core.Builders;
using MTPR.Agent.Core.Executors;
using MTPR.Agent.Core.Formatters;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Models.Repositories;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Parsers;
using MTPR.Agent.Core.Registries;
using MTPR.Agent.Core.Runners;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Validators;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Agents.Runners;

/// <summary>
/// What the execution log tells about the calls and the words of a model, so that a run can be shown without reading its messages.
/// </summary>
public sealed class AgentRunnerEventTests : UnitTest
{
    private static readonly FileChange change = new("a.txt", FileChangeType.Added, 1, 0, "@@ -0,0 +1,1 @@\n+a");
    private static readonly BuildDiagnostic diagnostic = new("A.cs", 1, 2, "error", "CS1002", "; expected");
    private static readonly TestSummary tests = new(3, 0, 1, []);

    private readonly SpyAgentLogger logger = new();

    [Theory]
    [InlineData(ToolCallForm.Text)]
    [InlineData(ToolCallForm.Native)]
    public async Task RunAsync_Should_DescribeACall_WhenItStarts_AndWhatCameOfIt_WhenItEnds(ToolCallForm form)
    {
        var tool = new DelegateTool("write_file", (call, _) => Task.FromResult(
            new ToolResult(call.Id, ToolStatus.Failed, "Half done.") { Changes = [change], Diagnostics = [diagnostic], Tests = tests }));
        var runner = createRunner([tool], new SequencedLanguageModel(calling(form, string.Empty, "write_file", """{"path":"a.txt"}"""), answer("Done.")), form);

        await runner.RunAsync(new AgentTask("task"), CancellationToken.None);

        var started = logger.Events.Single(e => e.Kind == AgentEventKind.ToolStarted).Call!;
        var completed = logger.Events.Single(e => e.Kind == AgentEventKind.ToolCompleted).Call!;

        (started.Id, started.Tool, started.ParentId, started.Arguments.GetRawText()).Should().Be(("call-1-1", "write_file", null, """{"path":"a.txt"}"""));
        started.Status.Should().BeNull();
        started.Result.Should().BeNull();

        completed.Should().BeEquivalentTo(
            started with { Status = ToolStatus.Failed, Result = "Half done.", Changes = [change], Diagnostics = [diagnostic], Tests = tests },
            options => options.ComparingByMembers<ToolCallReport>().Excluding(call => call.Arguments));
        completed.Arguments.Should().Be(started.Arguments);

        // Only an event about a call describes one.
        logger.Events.Where(e => e.Kind is not (AgentEventKind.ToolStarted or AgentEventKind.ToolCompleted)).Should().OnlyContain(e => e.Call == null);
    }

    [Fact]
    public async Task RunAsync_Should_NameTheCompositeCall_InTheDescriptionOfItsSteps()
    {
        var model = new SequencedLanguageModel(calling(ToolCallForm.Text, string.Empty, "verify", "{}"), answer("Done."));
        var runner = createRunner([new StubCompositeTool("verify", "build"), new StubTool("build")], model, ToolCallForm.Text);

        await runner.RunAsync(new AgentTask("task"), CancellationToken.None);

        logger.Events.Where(e => e.Call is not null).Select(e => (e.Call!.Id, e.Call.ParentId, e.Call.Tool, e.Call.Status)).Should().Equal(
            ("call-1-1", null, "verify", null),
            ("call-1-1.1", "call-1-1", "build", null),
            ("call-1-1.1", "call-1-1", "build", ToolStatus.Succeeded),
            ("call-1-1", null, "verify", ToolStatus.Succeeded));
    }

    [Theory]
    [InlineData(ToolCallForm.Text)]
    [InlineData(ToolCallForm.Native)]
    public async Task RunAsync_Should_LogWhatTheModelWritesBesideItsCalls_BeforeTheyRun(ToolCallForm form)
    {
        var model = new SequencedLanguageModel(calling(form, "\n  I read the **file** first.\n\n", "read_file", "{}"), answer("Done."));
        var runner = createRunner([new StubTool("read_file")], model, form);

        await runner.RunAsync(new AgentTask("task"), CancellationToken.None);

        // The answer that ends the run is its outcome, and no comment.
        logger.Events.Select(e => (e.Kind, e.Iteration, e.Message)).Should().ContainInConsecutiveOrder(
            (AgentEventKind.ModelCommented, 1, "I read the **file** first."),
            (AgentEventKind.ToolStarted, 1, "read_file (call-1-1)"));
        logger.Events.Should().ContainSingle(e => e.Kind == AgentEventKind.ModelCommented);
    }

    [Theory]
    [InlineData(ToolCallForm.Text)]
    [InlineData(ToolCallForm.Native)]
    public async Task RunAsync_Should_LogNoComment_When_TheModelWritesNothingBesideItsCalls(ToolCallForm form)
    {
        var runner = createRunner([new StubTool("read_file")], new SequencedLanguageModel(calling(form, " \n", "read_file", "{}"), answer("Done.")), form);

        await runner.RunAsync(new AgentTask("task"), CancellationToken.None);

        logger.Events.Should().NotContain(e => e.Kind == AgentEventKind.ModelCommented);
    }

    [Fact]
    public async Task RunAsync_Should_LogAnAnswerThatIsNotAccepted_BeforeTheReason()
    {
        var criteria = Substitute.For<ICompletionCriteria>();
        criteria.GetUnmetAsync(Arg.Any<CodingSession>(), Arg.Any<CancellationToken>()).Returns(
            Task.FromResult<IReadOnlyList<string>>(["Build the project."]),
            Task.FromResult<IReadOnlyList<string>>([]));
        var runner = createRunner([new StubTool("read_file")], new SequencedLanguageModel(answer("Everything is done."), answer("Done.")), ToolCallForm.Text, criteria);

        await runner.RunAsync(new AgentTask("task"), CancellationToken.None);

        logger.Events.Select(e => e.Kind).Should().ContainInConsecutiveOrder(AgentEventKind.ModelResponded, AgentEventKind.ModelCommented, AgentEventKind.Warning);
        logger.Events.Single(e => e.Kind == AgentEventKind.ModelCommented).Message.Should().Be("Everything is done.");
    }

    [Fact]
    public async Task RunAsync_Should_LogAnAnswerThatWasCutOff()
    {
        var model = new SequencedLanguageModel(new LanguageModelResponse("The first half of an ans", FinishReason.Length, null));
        var runner = createRunner([new StubTool("read_file")], model, ToolCallForm.Text);

        var actual = await runner.RunAsync(new AgentTask("task"), CancellationToken.None);

        actual.Status.Should().Be(AgentStatus.Failed);
        logger.Events.Single(e => e.Kind == AgentEventKind.ModelCommented).Message.Should().Be("The first half of an ans");
    }

    [Theory]
    [InlineData(ToolCallForm.Text, "<tool_call>{\"name\":\"read_file\"}</tool_call>")]
    [InlineData(ToolCallForm.Native, "```tool_call\n{\"name\":\"read_file\"}\n```")]
    public async Task RunAsync_Should_LogNoComment_When_TheReplyIsACallThatCannotBeRead(ToolCallForm form, string reply)
    {
        var runner = createRunner([new StubTool("read_file")], new SequencedLanguageModel(answer(reply), answer("Done.")), form);

        await runner.RunAsync(new AgentTask("task"), CancellationToken.None);

        // The warning says what is wrong with the reply. Its markup is nothing that the model has to say.
        logger.Events.Should().ContainSingle(e => e.Kind == AgentEventKind.Warning);
        logger.Events.Should().NotContain(e => e.Kind == AgentEventKind.ModelCommented);
    }

    [Theory]
    [InlineData(ToolCallForm.Text, FinishReason.Stop)]
    [InlineData(ToolCallForm.Native, FinishReason.Stop)]
    [InlineData(ToolCallForm.Text, FinishReason.Length)]
    public async Task RunAsync_Should_LogWhatTheModelSays_WithoutTheCallThatCannotBeRead(ToolCallForm form, FinishReason finish)
    {
        var reply = new LanguageModelResponse("I read the file first.\n\n<invoke name=\"read_file\">\n</invoke>", finish, null);
        var runner = createRunner([new StubTool("read_file")], new SequencedLanguageModel(reply, answer("Done.")), form);

        await runner.RunAsync(new AgentTask("task"), CancellationToken.None);

        logger.Events.Single(e => e.Kind == AgentEventKind.ModelCommented).Message.Should().Be("I read the file first.");
    }

    private static LanguageModelResponse answer(string content) => new(content, FinishReason.Stop, null);

    private static LanguageModelResponse calling(ToolCallForm form, string content, string tool, string arguments) =>
        form == ToolCallForm.Text
            ? answer($"{content}```tool_call\n{{\"name\":\"{tool}\",\"arguments\":{arguments}}}\n```")
            : new(content, FinishReason.ToolCalls, null) { ToolCalls = [new NativeToolCall("native", tool, arguments)] };

    private AgentRunner createRunner(ITool[] tools, ILanguageModel model, ToolCallForm form, ICompletionCriteria? criteria = null)
    {
        var registry = new ToolRegistry(tools);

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
