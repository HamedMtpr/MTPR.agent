using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Coding;
using MTPR.Agent.Core.Builders;
using MTPR.Agent.Core.Conversations;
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
using MTPR.Agent.Core.Tests.Tools;
using MTPR.Agent.Core.Validators;

namespace MTPR.Agent.Core.Tests.Conversations;

/// <summary>
/// Sends the messages of a conversation as a host does: with a new runner and a new session for every message.
/// </summary>
public sealed class RunConversationTests : WorkspaceTestBase
{
    private const string commit = "0123456789abcdef0123456789abcdef01234567";
    private const string readCall = "```tool_call\n{ \"name\": \"read_file\", \"arguments\": {} }\n```";

    private readonly AgentConversation conversation = new() { Service = "first" };
    private readonly SpyAgentLogger logger = new();
    private readonly SortedSet<string> changed = new(StringComparer.Ordinal);

    private AgentOptions options = new("test-model");
    private CodingSession session = new();
    private ICompletionCriteria criteria = new StubCompletionCriteria();
    private bool isRepository = true;

    [Fact]
    public async Task SecondMessage_Should_StartWithEverythingOfTheFirst_AndTheSameInstructions()
    {
        var content = text('c', 2_000);
        var tool = returning("read_file", content);
        var first = new SequencedLanguageModel(answer(readCall), answer("The first answer."));
        var second = new SequencedLanguageModel(answer("The second answer."));

        await send("The first message.", first, tool);
        var actual = await send("The second message.", second, tool);

        actual.Status.Should().Be(AgentStatus.Succeeded);
        actual.Iterations.Should().Be(1);
        first.Requests[0].Messages.Should().HaveCount(2);

        // The provider finds the start of this request in its cache, because it is what the last request of the run before began with.
        var messages = second.Requests[0].Messages;
        messages.Take(4).Should().Equal(first.Requests[1].Messages);
        messages.Skip(4).Select(message => (message.Role, message.Content)).Should().Equal(
            (ChatRole.Assistant, "The first answer."),
            (ChatRole.User, "The second message."));
        messages[3].Content.Should().Contain(content);

        conversation.Turns.Should().BeEquivalentTo(
            [
                new ConversationTurn("The first message.", "The first answer.", AgentStatus.Succeeded, []),
                new ConversationTurn("The second message.", "The second answer.", AgentStatus.Succeeded, []),
            ],
            comparison => comparison.WithStrictOrdering());
        logger.Events.Should().NotContain(item => item.Kind == AgentEventKind.ConversationCompacted || item.Kind == AgentEventKind.ConversationDigested);
    }

    [Fact]
    public async Task ThirdMessage_Should_ShortenTheStepsOfTheFirst_AndKeepWhatWasSaid()
    {
        var request = text('r', 1_000);
        var said = text('a', 1_000);
        var tool = returning("read_file", text('c', 2_000));
        var third = new SequencedLanguageModel(answer("The third answer."));

        await send(request, new SequencedLanguageModel(answer(readCall), answer(said)), tool);
        await send("The second message.", new SequencedLanguageModel(answer(readCall), answer("The second answer.")), tool);
        await send("The third message.", third, tool);

        var contents = third.Requests[0].Messages.Skip(1).Select(message => message.Content).ToList();

        contents.Should().HaveCount(9);
        contents[0].Should().Be(request);
        contents[2].Should().HaveLength(300 + notice(contents[2]).Length).And.Contain("more characters of this earlier message were removed");
        contents[3].Should().Be(said);
        contents[4].Should().Be("The second message.");

        // The message before the last one is what the last one refers to most, so its steps stay.
        contents[6].Should().Contain(text('c', 2_000));
        contents[7].Should().Be("The second answer.");
        contents[8].Should().Be("The third message.");
        logger.Events.Should().ContainSingle(item => item.Kind == AgentEventKind.ConversationCompacted)
            .Which.Message.Should().Be("1 message(s) of earlier runs were shortened; what the user wrote and the answers stay in full.");
    }

    [Fact]
    public async Task ARunThatEndsBetweenTwoCalls_Should_LeaveAConversationThatAProviderAccepts()
    {
        options = new("test-model", toolCalls: ToolCallForm.Native);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var cancelling = new DelegateTool(
            "read_file",
            async (call, _) =>
            {
                await cancellation.CancelAsync();

                return new(call.Id, ToolStatus.Succeeded, "The content.");
            });
        var second = new SequencedLanguageModel(answer("The second answer."));

        var ended = await sendUntilCancelled("Read both files.", new SequencedLanguageModel(calls(call("a"), call("b"))), [cancelling], cancellation.Token);
        await send("Go on.", second, cancelling);

        ended.Status.Should().Be(AgentStatus.Cancelled);

        var messages = second.Requests[0].Messages.Skip(1).ToList();
        messages.Select(message => message.Role).Should().Equal(
            ChatRole.User, ChatRole.Assistant, ChatRole.Tool, ChatRole.Tool, ChatRole.Assistant, ChatRole.User);
        messages[1].ToolCalls.Select(item => item.Id).Should().Equal("a", "b");
        messages[2].Should().Match<ChatMessage>(message => message.ToolCallId == "a" && !message.IsError);
        messages[3].Should().Match<ChatMessage>(message => message.ToolCallId == "b" && message.ToolName == "read_file" && message.IsError);
        messages[3].Content.Should().Be("Failed\nThe run ended before this call returned a result.");
        messages[4].Content.Should().Be("(The run ended here without an answer.)");
        messages[5].Content.Should().Be(
            "Go on.\n\n[Notes of the agent program, not of the user:\n"
            + "- The run of the message before ended without an answer: Cancelled. The run was cancelled. It changed no file.]");
    }

    [Fact]
    public async Task ARunThatEndsAfterTheResultsOfItsCalls_Should_GetAnAnswerThatSaysSo()
    {
        options = new("test-model", maxIterations: 1);
        var tool = returning("read_file", "The content.");
        var second = new SequencedLanguageModel(answer("The second answer."));

        var ended = await send("Read the file.", new SequencedLanguageModel(answer(readCall)), tool);
        await send("Go on.", second, tool);

        ended.Status.Should().Be(AgentStatus.IterationLimitReached);

        var messages = second.Requests[0].Messages.Skip(1).ToList();
        messages.Select(message => message.Role).Should().Equal(ChatRole.User, ChatRole.Assistant, ChatRole.User, ChatRole.Assistant, ChatRole.User);
        messages[3].Content.Should().Be("(The run ended here without an answer.)");
        messages[4].Content.Should().Contain("ended without an answer: IterationLimitReached. Stopped after 1 iterations without completing the task.");
    }

    [Fact]
    public async Task ARunWhoseLastTextIsNoAnswer_Should_NotKeepItInFull()
    {
        var cutOff = text('x', 1_000);
        var third = new SequencedLanguageModel(answer("The third answer."));

        await send("The first message.", new SequencedLanguageModel(new LanguageModelResponse(cutOff, FinishReason.Length, null)));
        await send("The second message.", new SequencedLanguageModel(answer("The second answer.")));
        await send("The third message.", third);

        var messages = third.Requests[0].Messages.Skip(1).ToList();

        messages.Should().HaveCount(5);
        messages[1].Role.Should().Be(ChatRole.Assistant);
        messages[1].Content.Should().StartWith(text('x', 300)).And.Contain("700 more characters of this earlier message were removed");

        // The note belongs to the message that followed. The third message follows a run that answered.
        messages[2].Content.Should().Contain("ended without an answer: Failed. The response was cut off by the token limit.");
        messages[4].Content.Should().Be("The third message.");
    }

    [Theory]
    [InlineData("service")]
    [InlineData("model")]
    [InlineData("form")]
    public async Task AnotherServiceModelOrForm_Should_GoOnWithADigest(string difference)
    {
        var tool = returning("read_file", "The content.");
        var second = new SequencedLanguageModel(answer("The second answer."), answer("The third answer."));

        await send("The first message.", new SequencedLanguageModel(answer(readCall), answer("The first answer.")), tool);

        if (difference == "service")
        {
            conversation.Service = "second";
        }
        else
        {
            options = difference == "model" ? new("other-model") : new("test-model", toolCalls: ToolCallForm.Native);
        }

        await send("The second message.", second, tool);
        await send("The third message.", second, tool);

        var messages = second.Requests[0].Messages;
        messages.Should().HaveCount(2);
        messages[1].Content.Should().Contain("The first message.").And.Contain("The first answer.").And.EndWith("The second message.");
        messages[1].Content.Should().NotContain("The content.");
        (second.Requests[0].Tools.Count > 0).Should().Be(difference == "form");

        // From the digest on the conversation goes on as every other one.
        second.Requests[1].Messages.Take(2).Should().Equal(messages);
        second.Requests[1].Messages.Skip(2).Select(message => message.Content).Should().Equal("The second answer.", "The third message.");
        logger.Events.Should().ContainSingle(item => item.Kind == AgentEventKind.ConversationDigested)
            .Which.Message.Should().Be(
                "The conversation goes on with a digest of its 1 earlier message(s), because another service, another model or another form of the tool calls answers from now on.");
    }

    [Fact]
    public async Task WhatStaysInFull_Should_LeaveAQuarterOfTheLimitToTheRun()
    {
        var instructions = new SystemPromptBuilder().Build([], ToolCallForm.Text).ReplaceLineEndings("\n").Length;
        var limit = 2 * instructions + 8_000;

        options = new("test-model", maxConversationCharacters: limit);

        // The instructions, the first message, its answer and the second message take three quarters of the limit, and one character more with the third.
        var free = limit - (limit / 4) - instructions - "First answer.".Length - "Second.".Length;
        var fitting = new SequencedLanguageModel(answer("Second answer."));
        var third = new SequencedLanguageModel(answer("Third answer."));

        await send(text('r', free), new SequencedLanguageModel(answer("First answer.")));
        await send("Second.", fitting);
        await send("Third.", third);

        fitting.Requests[0].Messages.Should().HaveCount(4);
        third.Requests[0].Messages.Should().HaveCount(2);
        third.Requests[0].Messages[1].Content.Should().Contain("Second.").And.Contain("Second answer.").And.EndWith("Third.");
        logger.Events.Should().ContainSingle(item => item.Kind == AgentEventKind.ConversationDigested)
            .Which.Message.Should().Be(
                $"The conversation goes on with a digest of its 2 earlier message(s), because what stays of it in full takes more than three quarters of the {limit} characters that it can have.");
    }

    [Fact]
    public async Task AFileThatChangedBetweenTwoMessages_Should_BeNamedToTheModel()
    {
        write("src/A.cs", "by the agent");
        write("src/B.cs", "by the agent");
        changed.UnionWith(["src/A.cs", "src/B.cs"]);
        var second = new SequencedLanguageModel(answer("The second answer."), answer("The third answer."));

        await send("The first message.", new SequencedLanguageModel(answer("The first answer.")));
        write("src/B.cs", "by the user");
        write("src/C.cs", "by the user");
        changed.Add("src/C.cs");
        await send("The second message.", second);
        await send("The third message.", second);

        const string note = "Since the run of the message before, and not through the agent, there changed 2 file(s): src/B.cs, src/C.cs."
            + " Read what you need of them again before you rely on it.";
        second.Requests[0].Messages[^1].Content.Should().Be($"The second message.\n\n[Notes of the agent program, not of the user:\n- {note}]");
        second.Requests[1].Messages[^1].Content.Should().Be("The third message.");
        logger.Events.Should().ContainSingle(item => item.Kind == AgentEventKind.WorkspaceChanged).Which.Message.Should().Be(note);

        // What the user wrote is kept without the notes.
        conversation.Turns.Select(turn => turn.Request).Should().Equal("The first message.", "The second message.", "The third message.");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AWorkspaceWhoseStateIsNotKnown_Should_LeaveNoNote(bool knownBefore)
    {
        write("src/A.cs", "by the agent");
        changed.Add("src/A.cs");
        isRepository = knownBefore;
        var second = new SequencedLanguageModel(answer("The second answer."));

        await send("The first message.", new SequencedLanguageModel(answer("The first answer.")));
        write("src/A.cs", "by the user");
        isRepository = !knownBefore;
        await send("The second message.", second);

        second.Requests[0].Messages[^1].Content.Should().Be("The second message.");
    }

    [Fact]
    public async Task TheReview_Should_ReadTheEarlierMessagesWithTheTask()
    {
        await send("Add a method.", new SequencedLanguageModel(answer("I added it.")));
        var first = session.TaskRequirements;
        await send("Rename it.", new SequencedLanguageModel(answer("I renamed it.")));

        first.Should().Be("Add a method.");
        session.TaskRequirements.Should().Be(ConversationText.RequirementsOf(conversation.Turns.Take(1).ToList(), "Rename it."));
    }

    [Fact]
    public async Task ChangedFiles_Should_BeNamedOnceAndAsGitNamesThem()
    {
        var changing = new DelegateTool(
            "read_file",
            (call, _) =>
            {
                session.RecordChange("src\\A.cs".Replace('\\', Path.DirectorySeparatorChar));
                session.RecordChange("./src/A.cs");
                session.RecordChange(PathOf("src/B.cs"));
                session.RecordChange(string.Empty);

                return Task.FromResult(new ToolResult(call.Id, ToolStatus.Succeeded, "Done."));
            });

        await send("Change the files.", new SequencedLanguageModel(answer(readCall), answer("I changed them.")), changing);

        conversation.Turns.Single().ChangedPaths.Should().BeEquivalentTo("src/A.cs", "src/B.cs", string.Empty);
    }

    [Fact]
    public async Task ChangedFiles_Should_BothBeNamed_WhenOnlyTheCaseOfTheirPathsDiffers()
    {
        var changing = new DelegateTool(
            "read_file",
            (call, _) =>
            {
                session.RecordChange("src/Order.cs");
                session.RecordChange("src/order.cs");

                return Task.FromResult(new ToolResult(call.Id, ToolStatus.Succeeded, "Done."));
            });

        await send("Change the files.", new SequencedLanguageModel(answer(readCall), answer("I changed them.")), changing);

        // Git knows both of them, and a change that nobody names is a change that nobody reviews.
        conversation.Turns.Single().ChangedPaths.Should().BeEquivalentTo("src/Order.cs", "src/order.cs");
    }

    [Fact]
    public async Task AChangeWhosePathNoFileCanHave_Should_StayAsItIsWritten_AndNotEndTheRun()
    {
        const string impossible = "src/\0.cs";

        var result = await send("Change the file.", new SequencedLanguageModel(answer(readCall), answer("I could not.")), recordingChange(impossible));

        result.Status.Should().Be(AgentStatus.Succeeded);
        conversation.Turns.Single().ChangedPaths.Should().Equal(impossible);
    }

    [Fact]
    public async Task WhatAMessageVerified_Should_StayVerified_AsLongAsTheFilesKeepTheirContent()
    {
        write("src/A.cs", "first");
        write("src/B.cs", "first");
        changed.UnionWith(["src/A.cs", "src/B.cs"]);
        var changing = recordingChange("src/A.cs");

        await send("Change the file.", new SequencedLanguageModel(answer(readCall), answer("I changed it.")), changing);
        await send("What did you change?", new SequencedLanguageModel(answer("The first file.")));
        var afterChange = session.VerifiedEarlier;
        write("src/B.cs", "by the user");
        await send("And the second one?", new SequencedLanguageModel(answer("I did not change it.")));
        await send("Fine.", new SequencedLanguageModel(answer("Good.")));

        afterChange.Keys.Should().BeEquivalentTo("src/A.cs", "src/B.cs");
        session.VerifiedEarlier.Keys.Should().BeEquivalentTo("src/A.cs");
    }

    [Fact]
    public async Task ARunThatDidNotSucceed_Should_VerifyNothing_AndKeepWhatItDidNotTouch()
    {
        write("src/A.cs", "first");
        write("src/B.cs", "first");
        changed.Add("src/A.cs");

        await send("Change the file.", new SequencedLanguageModel(answer(readCall), answer("I changed it.")), recordingChange("src/A.cs"));
        changed.Add("src/B.cs");
        await send("Change the other one.", new SequencedLanguageModel(answer(readCall), answer(string.Empty)), recordingChange("src/B.cs"));
        await send("Go on.", new SequencedLanguageModel(answer("Done.")));

        session.VerifiedEarlier.Keys.Should().BeEquivalentTo("src/A.cs");
    }

    [Fact]
    public async Task AWorkspaceThatCannotBeRead_Should_LeaveNothingVerified()
    {
        write("src/A.cs", "first");
        changed.Add("src/A.cs");

        await send("Change the file.", new SequencedLanguageModel(answer(readCall), answer("I changed it.")), recordingChange("src/A.cs"));
        isRepository = false;
        await send("What did you change?", new SequencedLanguageModel(answer("The first file.")));
        isRepository = true;
        await send("Fine.", new SequencedLanguageModel(answer("Good.")));

        session.VerifiedEarlier.Should().BeEmpty();
    }

    [Fact]
    public async Task AServiceThatTheHostSetsDuringARun_Should_NotBelongToTheRun()
    {
        var changing = new SequencedLanguageModel(
            (Func<CancellationToken, Task<LanguageModelResponse>>)(_ =>
            {
                conversation.Service = "second";

                return Task.FromResult(answer("The first answer."));
            }));
        var second = new SequencedLanguageModel(answer("The second answer."));

        await send("The first message.", changing);
        await send("The second message.", second);

        logger.Events.Should().ContainSingle(item => item.Kind == AgentEventKind.ConversationDigested);
        second.Requests[0].Messages.Should().HaveCount(2);
    }

    [Fact]
    public async Task AServiceThatRefusedTheTools_Should_BeAskedInTextByTheNextMessage()
    {
        options = new("test-model", toolCalls: ToolCallForm.Auto);
        var tool = returning("read_file", "The content.");
        var first = new SequencedLanguageModel(new LanguageModelException("Tools are not supported.", 400), answer("The first answer."));
        var second = new SequencedLanguageModel(answer(readCall), answer("The second answer."));

        await send("The first message.", first, tool);
        var actual = await send("The second message.", second, tool);

        actual.Summary.Should().Be("The second answer.");
        second.Requests.Should().OnlyContain(request => request.Tools.Count == 0);
        second.Requests[0].Messages.Take(2).Should().Equal(first.Requests[1].Messages);
        logger.Events.Should().ContainSingle(item => item.Kind == AgentEventKind.NativeToolsRefused);
        logger.Events.Should().NotContain(item => item.Kind == AgentEventKind.ConversationDigested);
    }

    [Fact]
    public async Task AServiceThatAnswered_Should_NotFallBackToText_When_ItRefusesALaterMessage()
    {
        options = new("test-model", toolCalls: ToolCallForm.Auto);
        var tool = returning("read_file", "The content.");

        await send("The first message.", new SequencedLanguageModel(answer("The first answer.")), tool);
        var actual = await send("The second message.", new SequencedLanguageModel(new LanguageModelException("The request is invalid.", 400)), tool);

        actual.Status.Should().Be(AgentStatus.Failed);
        logger.Events.Should().NotContain(item => item.Kind == AgentEventKind.NativeToolsRefused);
    }

    [Fact]
    public async Task AMessageThatIsNotAccepted_Should_StayWithItsRun()
    {
        var unmet = Substitute.For<ICompletionCriteria>();
        unmet.GetUnmetAsync(Arg.Any<CodingSession>(), Arg.Any<CancellationToken>()).Returns(_ => ["Run the tests."], _ => []);
        criteria = unmet;
        var second = new SequencedLanguageModel(answer("The second answer."));

        await send("The first message.", new SequencedLanguageModel(answer("Too early."), answer("Now it is done.")));
        await send("The second message.", second);

        second.Requests[0].Messages.Skip(1).Select(message => message.Role).Should().Equal(
            ChatRole.User, ChatRole.Assistant, ChatRole.User, ChatRole.Assistant, ChatRole.User);
        conversation.Turns[0].Answer.Should().Be("Now it is done.");
    }

    [Fact]
    public async Task Calls_Should_Throw_When_AnArgumentIsMissing()
    {
        var target = createConversation();
        var task = new AgentTask("A message.");
        var state = new AgentExecutionState(new Conversation());
        var result = new AgentResult(AgentStatus.Succeeded, "Done.", 1);

        await FluentActions.Awaiting(() => target.ContinueAsync(null!, (_, _) => "instructions", TestContext.Current.CancellationToken)).Should().ThrowAsync<ArgumentNullException>();
        await FluentActions.Awaiting(() => target.ContinueAsync(task, null!, TestContext.Current.CancellationToken)).Should().ThrowAsync<ArgumentNullException>();
        await FluentActions.Awaiting(() => target.KeepAsync(null!, state, result, TestContext.Current.CancellationToken)).Should().ThrowAsync<ArgumentNullException>();
        await FluentActions.Awaiting(() => target.KeepAsync(task, null!, result, TestContext.Current.CancellationToken)).Should().ThrowAsync<ArgumentNullException>();
        await FluentActions.Awaiting(() => target.KeepAsync(task, state, null!, TestContext.Current.CancellationToken)).Should().ThrowAsync<ArgumentNullException>();
    }

    private static string text(char character, int length) => new(character, length);

    private static string notice(string shortened) => shortened[300..];

    private static LanguageModelResponse answer(string content) => new(content, FinishReason.Stop, null);

    private static LanguageModelResponse calls(params NativeToolCall[] calls) => new(string.Empty, FinishReason.ToolCalls, null) { ToolCalls = calls };

    private static NativeToolCall call(string id) => new(id, "read_file", "{}");

    private static DelegateTool returning(string name, string content) =>
        new(name, (call, _) => Task.FromResult(new ToolResult(call.Id, ToolStatus.Succeeded, content)));

    private DelegateTool recordingChange(string path) =>
        new(
            "read_file",
            (call, _) =>
            {
                session.RecordChange(path);

                return Task.FromResult(new ToolResult(call.Id, ToolStatus.Succeeded, "Done."));
            });

    private void write(string path, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(PathOf(path))!);
        File.WriteAllText(PathOf(path), content);
    }

    private Task<AgentResult> send(string message, ILanguageModel model, params ITool[] tools) =>
        sendUntilCancelled(message, model, tools, TestContext.Current.CancellationToken);

    private Task<AgentResult> sendUntilCancelled(string message, ILanguageModel model, ITool[] tools, CancellationToken cancellationToken)
    {
        session = new();

        var registry = new ToolRegistry(tools);
        var runner = new AgentRunner(
            model,
            registry,
            new ToolExecutor(registry, new JsonSchemaValidator()),
            new ToolCallParser(),
            new SystemPromptBuilder(),
            new ToolResultFormatter(),
            logger,
            options,
            criteria,
            session,
            conversation: createConversation());

        return runner.RunAsync(new AgentTask(message), cancellationToken);
    }

    private RunConversation createConversation() =>
        new(conversation, session, options, new WorkspaceStateReader(Root, new ScriptedCommandRunner(answerOfGit)), logger);

    private CommandResult answerOfGit(IReadOnlyList<string> arguments)
    {
        if (!isRepository)
        {
            return new(128, "fatal: not a git repository");
        }

        return arguments[0] switch
        {
            "rev-parse" => new(0, $"{commit}\n"),
            "ls-files" => new(0, string.Empty),
            _ => new(0, string.Concat(changed.Select(path => $"{path}\0"))),
        };
    }
}
