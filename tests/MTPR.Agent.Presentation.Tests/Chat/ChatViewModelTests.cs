using System.Text.Json.Nodes;
using MTPR.Agent.Client;
using MTPR.Agent.Presentation.Chat;
using MTPR.Agent.Presentation.Tests.TestDoubles;

namespace MTPR.Agent.Presentation.Tests.Chat;

public sealed class ChatViewModelTests : PresentationTest
{
    private const string question = Events.Question;
    private const string automatic = """{ "permissions": { "mode": "automatic" } }""";

    private static readonly string writeNotes = ScriptedModel.ToolCall("write_file", """{"path":"NOTES.md","content":"A note."}""");

    [Fact]
    public Task Chat_Should_ShowLiveWhatTheAgentDoes_AndItsAnswer() => Ui(async () =>
    {
        Models.Enqueue(new ScriptedModel(ReadReadme, Answer));

        var session = await Other.OpenSessionAsync(new(Workspace), Token);

        await using var chat = ChatOf(ClientOf(Host));

        // Without a session and without a message nothing can be sent, and nothing works that could be stopped.
        chat.Hint.Should().StartWith("Open the folder of a repository");
        chat.SendCommand.CanExecute(null).Should().BeFalse();
        chat.StopCommand.CanExecute(null).Should().BeFalse();
        chat.Settings.Should().BeNull();

        await chat.AttachAsync(session);

        chat.Workspace.Should().Be(session.Workspace);
        chat.Hint.Should().StartWith("Ask the agent something about the code");
        chat.HasConversation.Should().BeFalse();
        chat.Total.Should().BeEmpty();
        chat.Settings!.Permission!.Name.Should().Be("readOnly");
        chat.SendCommand.CanExecute(null).Should().BeFalse();

        chat.MessageText = question;

        chat.MessageText.Should().Be(question);
        chat.SendCommand.CanExecute(null).Should().BeTrue();
        chat.StopCommand.CanExecute(null).Should().BeFalse();

        await chat.SendCommand.ExecuteAsync(null);

        chat.MessageText.Should().BeEmpty();

        await UntilAsync(() => outcomeOf(chat) is not null, "the answer");

        chat.Problem.Should().BeNull();
        chat.IsRunning.Should().BeFalse();
        chat.Activity.Should().BeEmpty();
        chat.Hint.Should().BeEmpty();
        (chat.ModelCalls, chat.ToolCalls, chat.Denials, chat.Retries, chat.Iteration).Should().Be((2, 1, 0, 0, 2));
        chat.Approvals.Should().BeEmpty();
        chat.HasConversation.Should().BeTrue();
        chat.Total.Should().Be("1 message, unknown cost");

        var turn = chat.Turns.Should().ContainSingle().Which;

        turn.Author.Should().Be("You");
        turn.Text.Should().Be(question);
        turn.Steps.Should().ContainSingle().Which.Should().BeOfType<ToolCallViewModel>()
            .Which.Should().BeEquivalentTo(new { Title = "Read file", Subject = "README.md", HasSucceeded = true });
        turn.Answer.Should().ContainSingle().Which.Text.Should().Be(Answer);
        turn.Outcome!.Title.Should().Be("Succeeded after 2 iterations");
        turn.Outcome.Succeeded.Should().BeTrue();
        turn.Outcome.Summary.Should().Be(Answer);
        turn.Outcome.Changes.Should().Be("No file changed");
        turn.Outcome.Cost.Should().Be("Unknown: the settings give no price for the model");
        turn.Outcome.Usage.Should().StartWith(["2 model calls, 0 retried", "20 prompt tokens and 10 completion tokens"]);
        turn.Outcome.Usage[2].Should().StartWith("1 tool call, ");
    });

    [Fact]
    public Task Chat_Should_GoOnWithTheConversation_UntilTheUserStartsANewOne() => Ui(async () =>
    {
        var session = await Other.OpenSessionAsync(new(Workspace), Token);

        await using var chat = ChatOf(ClientOf(Host));

        await chat.AttachAsync(session);

        foreach (var (message, isNew) in new[] { (question, true), ("And in Persian?", false), ("Is there a license?", true) })
        {
            var expected = chat.Turns.Count + 1;

            Models.Enqueue(new ScriptedModel(ReadReadme, Answer));
            chat.MessageText = $"  {message}\n";
            chat.StartsConversation = isNew;

            await chat.SendCommand.ExecuteAsync(null);

            chat.StartsConversation.Should().BeFalse();

            await UntilAsync(() => chat.Turns.Count == expected && outcomeOf(chat) is not null, $"the answer to '{message}'");
        }

        chat.Turns.Select(turn => turn.Text).Should().Equal(question, "And in Persian?", "Is there a license?");
        chat.Turns.Select(turn => turn.Divider.Length > 0).Should().Equal(false, false, true);
        chat.Turns[2].Divider.Should().Be("A new conversation begins here. The agent knows nothing of the messages above.");

        // The steps make room for what comes next, and the answers stay.
        chat.Turns.Select(turn => turn.AreStepsShown).Should().Equal(false, false, true);
        chat.Turns.Should().OnlyContain(turn => turn.HasSteps && turn.Answer.Count == 1);

        // The total is the one of the conversation that goes on.
        chat.Total.Should().Be("1 message, unknown cost");
        (chat.ModelCalls, chat.ToolCalls).Should().Be((2, 1));

        (await Other.GetSessionAsync(session.Id, Token)).Runs.Select(run => (run.Task.Conversation, run.Task.Message)).Should().Equal((1, 1), (1, 2), (2, 1));
    });

    [Fact]
    public Task Send_Should_KeepWhatTheUserWritesAndChoosesMeanwhile() => Ui(async () =>
    {
        TaskCompletionSource release = new();
        LineHandler line = new() { Holds = LineHandler.To("/runs"), Release = release.Task };

        Models.Enqueue(new ScriptedModel(Answer));

        await using var chat = ChatOf(ClientOf(Host, line: line));

        await chat.AttachAsync(await Other.OpenSessionAsync(new(Workspace), Token));
        chat.MessageText = question;

        var sending = chat.SendCommand.ExecuteAsync(null);

        chat.MessageText = "And in Persian?";
        chat.StartsConversation = true;
        release.SetResult();
        await sending;

        chat.MessageText.Should().Be("And in Persian?");
        chat.StartsConversation.Should().BeTrue();

        await UntilAsync(() => outcomeOf(chat) is not null, "the answer");

        chat.Turns.Should().ContainSingle().Which.Text.Should().Be(question);
    });

    [Fact]
    public Task Send_Should_BeLeftToTheUser_WhenTheRunEndedDuringWhichTheNextMessageWasWritten() => Ui(async () =>
    {
        await askBeforeWritingAsync();
        Models.Enqueue(new ScriptedModel(writeNotes, Answer));
        Models.Enqueue(new ScriptedModel(Answer));

        var session = await Other.OpenSessionAsync(new(Workspace), Token);

        await using var chat = ChatOf(ClientOf(Host));

        await chat.AttachAsync(session);
        chat.MessageText = "Write a note.";
        await chat.SendCommand.ExecuteAsync(null);
        await UntilAsync(() => chat.Approvals.Count == 1, "the request for approval");

        chat.MessageText = "And in Persian?";

        chat.SendCommand.CanExecute(null).Should().BeFalse();

        await chat.Approvals[0].DenyCommand.ExecuteAsync(null);
        await UntilAsync(() => outcomeOf(chat) is not null, "the end of the run");

        // The message stays in its field, because the answer can change what the user wants to say next.
        chat.MessageText.Should().Be("And in Persian?");
        chat.IsRunning.Should().BeFalse();
        chat.SendCommand.CanExecute(null).Should().BeTrue();
        (await Other.GetSessionAsync(session.Id, Token)).Runs.Should().ContainSingle();

        await chat.SendCommand.ExecuteAsync(null);
        await UntilAsync(() => chat.Turns.Count == 2 && outcomeOf(chat) is not null, "the answer to the next message");

        chat.MessageText.Should().BeEmpty();
        chat.Turns.Select(turn => turn.Text).Should().Equal("Write a note.", "And in Persian?");
    });

    [Fact]
    public Task Send_Should_WaitForTheModeThatTheUserChoseBefore_SoThatTheRunAsks() => Ui(async () =>
    {
        TaskCompletionSource release = new();
        LineHandler line = new() { Release = release.Task };
        List<string> asked = [];
        var session = await Other.OpenSessionAsync(new(Workspace), Token);

        await Other.ChangeSessionSettingsAsync(session.Id, JsonNode.Parse(automatic)!.AsObject(), Token);
        Models.Enqueue(new ScriptedModel(writeNotes, Answer));

        await using var chat = ChatOf(ClientOf(Host, line: line));

        await chat.AttachAsync(session);

        chat.Settings!.Permission!.Name.Should().Be("automatic");

        // The user wants to be asked from now on and sends the message at once, while the choice is still on its way.
        line.Holds = request =>
        {
            asked.Add(request.RequestUri!.AbsolutePath);

            return LineHandler.To("/settings")(request);
        };
        chat.Settings.Permission = chat.Settings.Permissions[0];
        chat.MessageText = "Write a note.";

        var sending = chat.SendCommand.ExecuteAsync(null);

        chat.IsRunning.Should().BeTrue();
        asked.Should().NotBeEmpty().And.OnlyContain(path => path.EndsWith("/settings", StringComparison.Ordinal));

        release.SetResult();
        await sending;
        await UntilAsync(() => chat.Approvals.Count == 1, "the request for approval");

        File.Exists(Path.Combine(Workspace, "NOTES.md")).Should().BeFalse();
        chat.Problem.Should().BeNull();
        chat.Settings.Permission!.Name.Should().Be("default");
        chat.MessageText.Should().BeEmpty();

        await chat.Approvals[0].DenyCommand.ExecuteAsync(null);
        await UntilAsync(() => outcomeOf(chat) is not null, "the end of the run");
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Send_Should_StartNoRun_WhenTheServiceRefusesAChangeBeforeIt(bool another) => Ui(async () =>
    {
        const string reason = "A cost limit needs the price of the model 'scripted', because a cost that is not known cannot be limited.";

        var session = await Other.OpenSessionAsync(new(Workspace), Token);

        await using var chat = ChatOf(ClientOf(Host));

        await chat.AttachAsync(session);

        // The user limits the cost of the answer and sends the message at once, so a run without the limit is not what the user wants.
        chat.Settings!.Limits[0].Text = "0.5";
        chat.Settings.ApplyCommand.Execute(null);

        if (another)
        {
            chat.Settings.Permission = chat.Settings.Permissions[1];
        }

        chat.MessageText = question;
        chat.StartsConversation = true;
        await chat.SendCommand.ExecuteAsync(null);

        chat.Problem.Should().Be($"The message was not sent, because the service did not confirm the settings that were changed before it. {reason}");
        chat.IsRunning.Should().BeFalse();
        chat.MessageText.Should().Be(question);
        chat.StartsConversation.Should().BeTrue();
        chat.Settings.Permission!.Name.Should().Be(another ? "automatic" : "readOnly");
        chat.Settings.Limits[0].Text.Should().Be("0.5");
        (await Other.GetSessionAsync(session.Id, Token)).Runs.Should().BeEmpty();
        Unreachable.Should().BeEmpty();

        // The user read why, and sends the message all the same.
        Models.Enqueue(new ScriptedModel(Answer));
        await chat.SendCommand.ExecuteAsync(null);

        chat.Problem.Should().BeNull();
        chat.MessageText.Should().BeEmpty();

        await UntilAsync(() => outcomeOf(chat) is not null, "the answer");
    });

    [Fact]
    public Task Send_Should_StartNoRun_WhenAChangeBeforeItDoesNotArrive() => Ui(async () =>
    {
        TaskCompletionSource release = new();
        LineHandler line = new() { Release = release.Task };
        var session = await Other.OpenSessionAsync(new(Workspace), Token);

        await using var chat = ChatOf(ClientOf(Host, line: line));

        await chat.AttachAsync(session);
        line.Holds = LineHandler.To("/settings");
        line.Cuts = LineHandler.To("/settings");
        chat.Settings!.Permission = chat.Settings.Permissions[0];
        chat.MessageText = question;

        var sending = chat.SendCommand.ExecuteAsync(null);

        release.SetResult();
        await sending;

        chat.Problem.Should().Be("The message was not sent, because the service did not confirm the settings that were changed before it. The agent service cannot be reached.");
        chat.IsRunning.Should().BeFalse();
        chat.MessageText.Should().Be(question);
        chat.Settings.Permission!.Name.Should().Be("readOnly");
        (await Other.GetSessionAsync(session.Id, Token)).Runs.Should().BeEmpty();

        // The change is what did not arrive. The message was never on its way.
        Unreachable.Should().Equal("The agent service cannot be reached.");
    });

    [Fact]
    public Task Send_Should_StartNoRun_WhenTheChatLeftTheSessionWhileTheMessageWaited() => Ui(async () =>
    {
        TaskCompletionSource release = new();
        LineHandler line = new() { Release = release.Task };
        var elsewhere = Directory.CreateDirectory(Path.Combine(Root, "elsewhere")).FullName;
        var first = await Other.OpenSessionAsync(new(Workspace), Token);
        var second = await Other.OpenSessionAsync(new(elsewhere), Token);

        await using var chat = ChatOf(ClientOf(Host, line: line));

        await chat.AttachAsync(first);
        line.Holds = LineHandler.To("/settings");
        chat.Settings!.Permission = chat.Settings.Permissions[1];
        chat.MessageText = question;

        var sending = chat.SendCommand.ExecuteAsync(null);
        var attaching = chat.AttachAsync(second);

        await UntilAsync(() => chat.Workspace == elsewhere, "the other session");
        release.SetResult();
        await sending;
        await attaching;

        // The message belongs to neither session. It is still there, so the user decides whether to send it here.
        chat.Problem.Should().BeNull();
        chat.IsRunning.Should().BeFalse();
        chat.MessageText.Should().Be(question);
        chat.SendCommand.CanExecute(null).Should().BeTrue();
        chat.Settings!.Permission!.Name.Should().Be("readOnly");

        foreach (var session in new[] { first, second })
        {
            (await Other.GetSessionAsync(session.Id, Token)).Runs.Should().BeEmpty();
        }
    });

    [Fact]
    public Task Send_Should_LetTheRunWorkWithTheSettingsOfThatMoment_WhenTheUserChangesThemRightAfterIt() => Ui(async () =>
    {
        TaskCompletionSource release = new();
        LineHandler line = new() { Holds = LineHandler.To("/runs"), Release = release.Task };
        var session = await Other.OpenSessionAsync(new(Workspace), Token);

        await Other.ChangeSessionSettingsAsync(session.Id, JsonNode.Parse(automatic)!.AsObject(), Token);
        Models.Enqueue(new ScriptedModel(writeNotes, Answer));

        await using var chat = ChatOf(ClientOf(Host, line: line));

        await chat.AttachAsync(session);
        chat.MessageText = "Write a note.";

        var sending = chat.SendCommand.ExecuteAsync(null);

        chat.Settings!.Permission = chat.Settings.Permissions[0];

        var choosing = chat.Settings.ChooseCommand.ExecutionTask!;

        release.SetResult();
        await sending;
        await choosing;
        await UntilAsync(() => outcomeOf(chat) is not null, "the end of the run");

        // The choice counts from the next message on, as the application says, and this one was sent before.
        chat.Denials.Should().Be(0);
        outcomeOf(chat)!.ChangedFiles.Should().Equal("NOTES.md");
        chat.Settings.Permission!.Name.Should().Be("default");
        (await Other.GetSessionSettingsAsync(session.Id, Token)).Changes.ToJsonString().Should().Be("""{"permissions":{"mode":"default"}}""");
    });

    [Fact]
    public Task Stop_Should_EndTheRunAsCancelled() => Ui(async () =>
    {
        Models.Enqueue(new ScriptedModel(ScriptedModel.Forever));

        await using var chat = ChatOf(ClientOf(Host));

        await chat.AttachAsync(await Other.OpenSessionAsync(new(Workspace), Token));
        chat.MessageText = question;
        await chat.SendCommand.ExecuteAsync(null);

        // The run counts as working from the moment the user sent the message, so no second one can be sent.
        chat.MessageText = "And in Persian?";
        chat.IsRunning.Should().BeTrue();
        chat.SendCommand.CanExecute(null).Should().BeFalse();

        await UntilAsync(() => chat.Activity == "Waiting for the model.", "the call of the model");

        // The call was made and not answered, so it is not counted yet.
        chat.ModelCalls.Should().Be(0);
        chat.StopCommand.CanExecute(null).Should().BeTrue();

        await chat.StopCommand.ExecuteAsync(null);

        chat.StopCommand.CanExecute(null).Should().BeFalse();

        await UntilAsync(() => outcomeOf(chat) is not null, "the end of the run");

        outcomeOf(chat)!.Title.Should().StartWith("Cancelled after");
        outcomeOf(chat)!.Succeeded.Should().BeFalse();
        chat.IsRunning.Should().BeFalse();
        chat.Activity.Should().BeEmpty();
        chat.SendCommand.CanExecute(null).Should().BeTrue();
    });

    [Fact]
    public Task Send_Should_ShowWhatTheServiceRefused_AndKeepTheMessage() => Ui(async () =>
    {
        var invalid = Path.Combine(Root, "invalid.json");

        await File.WriteAllTextAsync(invalid, """{ "maxIterations": 0 }""", Token);

        var host = await StartAsync(OptionsOf("invalid") with { SettingsFiles = [SettingsFile, invalid] });
        var client = ClientOf(host);

        await using var chat = ChatOf(client);

        Models.Enqueue(new ScriptedModel(Answer));
        await chat.AttachAsync(await client.OpenSessionAsync(new(Workspace), Token));

        // The user can see that no run can start before a message is sent.
        chat.Settings!.SettingsProblem.Should().StartWith("The configuration of the agent is not valid.");

        chat.MessageText = question;
        chat.StartsConversation = true;
        await chat.SendCommand.ExecuteAsync(null);

        chat.Problem.Should().StartWith("The configuration of the agent is not valid.");
        chat.IsRunning.Should().BeFalse();
        chat.MessageText.Should().Be(question);
        chat.StartsConversation.Should().BeTrue();
        chat.SendCommand.CanExecute(null).Should().BeTrue();
        chat.Turns.Should().BeEmpty();

        // The service answered, so the connection is not lost.
        Unreachable.Should().BeEmpty();
    });

    [Fact]
    public Task Approval_Should_ShowTheChange_AndTheRunShouldGoOnWhenItIsApproved() => Ui(async () =>
    {
        await askBeforeWritingAsync();
        Models.Enqueue(new ScriptedModel(ScriptedModel.ToolCall("write_file", """{"path":"README.md","content":"# Sample\nThe sample greets everybody.\n"}"""), Answer));

        await using var chat = ChatOf(ClientOf(Host));

        await chat.AttachAsync(await Other.OpenSessionAsync(new(Workspace), Token));
        chat.MessageText = "Greet everybody.";
        await chat.SendCommand.ExecuteAsync(null);
        await UntilAsync(() => chat.Approvals.Count == 1, "the request for approval");

        var approval = chat.Approvals[0];

        approval.Id.Should().Be("run-1-approval-1");
        approval.Run.Should().Be("run-1");
        approval.Title.Should().Be("The agent asks for your approval: Write file");
        approval.Waits.Should().MatchRegex("^Without an answer it counts as denied at [0-9]{2}:[0-9]{2}:[0-9]{2}\\.$");
        approval.Changes.Should().ContainSingle().Which.Lines.Where(line => line.IsAdded || line.IsDeleted).Select(line => line.Sign + line.Text).Should()
            .Equal("-The sample greets people.", "+The sample greets everybody.");
        chat.Activity.Should().Be("Waiting for your approval.");
        chat.IsRunning.Should().BeTrue();

        await approval.ApproveCommand.ExecuteAsync(null);

        chat.Approvals.Should().BeEmpty();

        await UntilAsync(() => outcomeOf(chat) is not null, "the end of the run");

        chat.Denials.Should().Be(0);
        chat.Turns[0].Steps.OfType<ToolCallViewModel>().First().Should().BeEquivalentTo(
            new { Title = "Write file", Approval = "Approved by you", HasSucceeded = true, IsExpanded = true, Note = "+1 -1" });
        outcomeOf(chat)!.ChangedFiles.Should().Equal("README.md");
        (await File.ReadAllTextAsync(Path.Combine(Workspace, "README.md"), Token)).Should().Contain("everybody");
    });

    [Fact]
    public Task Approval_Should_StopTheCall_WhenTheUserDeniesIt() => Ui(async () =>
    {
        await askBeforeWritingAsync();
        Models.Enqueue(new ScriptedModel(ScriptedModel.ToolCall("write_file", """{"path":"NOTES.md","content":"A note."}"""), Answer));

        await using var chat = ChatOf(ClientOf(Host));

        await chat.AttachAsync(await Other.OpenSessionAsync(new(Workspace), Token));
        chat.MessageText = "Write a note.";
        await chat.SendCommand.ExecuteAsync(null);
        await UntilAsync(() => chat.Approvals.Count == 1, "the request for approval");
        await chat.Approvals[0].DenyCommand.ExecuteAsync(null);
        await UntilAsync(() => outcomeOf(chat) is not null, "the end of the run");

        (chat.Denials, chat.ToolCalls).Should().Be((1, 1));
        chat.Turns[0].Steps.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Approval = "Denied by you", HasFailed = true, State = ToolCallState.Denied });
        outcomeOf(chat)!.Changes.Should().Be("No file changed");
        File.Exists(Path.Combine(Workspace, "NOTES.md")).Should().BeFalse();
    });

    [Fact]
    public Task ToolCalls_Should_BeTheOnesThatTheUsageCounts_WhenACallRunsStepsOfItsOwn() => Ui(async () =>
    {
        await Other.ChangeSettingsAsync(
            JsonNode.Parse("""{ "verifyChange": true, "maxIterations": 1, "permissions": { "mode": "autonomous", "rules": [] } }""")!.AsObject(),
            Token);

        // The target is no project, so the verification ends at its first step: the build, which fails before it starts a command.
        Models.Enqueue(new ScriptedModel($"{ScriptedModel.ToolCall("verify_change", """{"target":"README.md"}""")}\n{ReadReadme}"));

        await using var chat = ChatOf(ClientOf(Host));

        await chat.AttachAsync(await Other.OpenSessionAsync(new(Workspace), Token));
        chat.MessageText = "Verify the change.";
        await chat.SendCommand.ExecuteAsync(null);
        await UntilAsync(() => outcomeOf(chat) is not null, "the end of the run");

        // Three calls are shown. The agent counts two of them, because the steps of verify_change count and its own call does not.
        var calls = chat.Turns[0].Steps.OfType<ToolCallViewModel>().ToList();

        calls.Select(call => call.Title).Should().Equal("Verify change", "Read file");
        calls[0].Steps.Select(call => call.Title).Should().Equal("Build project");
        chat.ToolCalls.Should().Be(2);
        outcomeOf(chat)!.Usage.Should().ContainSingle(line => line.StartsWith("2 tool calls, ", StringComparison.Ordinal));
    });

    [Fact]
    public Task Approval_Should_TakeTheAnswerOfAnotherClient_WhenThatOneCameFirst() => Ui(async () =>
    {
        await AskBeforeReadingAsync();
        Models.Enqueue(new ScriptedModel(ReadReadme, Answer));

        var session = await Other.OpenSessionAsync(new(Workspace), Token);

        await using var chat = ChatOf(ClientOf(Host));

        await chat.AttachAsync(session);
        chat.MessageText = question;
        await chat.SendCommand.ExecuteAsync(null);
        await UntilAsync(() => chat.Approvals.Count == 1, "the request for approval");

        var approval = chat.Approvals[0];

        await Other.AnswerAsync(session.Id, approval.Run, approval.Id, approved: true, Token);

        // The user answers a request that the console client decided a moment ago. The answer changes nothing, and is no failure.
        await approval.DenyCommand.ExecuteAsync(null);

        chat.Problem.Should().BeNull();
        chat.Approvals.Should().BeEmpty();

        await UntilAsync(() => outcomeOf(chat) is not null, "the end of the run");

        outcomeOf(chat)!.Succeeded.Should().BeTrue();
        chat.Turns[0].Steps.Should().ContainSingle().Which.Should().BeOfType<ToolCallViewModel>().Which.Approval.Should().Be("Approved by console");
    });

    [Fact]
    public Task Chat_Should_ShowTheRunsThatAnotherClientStarted_AndStopTheOneThatWorks() => Ui(async () =>
    {
        Models.Enqueue(new ScriptedModel(Answer));
        Models.Enqueue(new ScriptedModel(ScriptedModel.Forever));

        var session = await Other.OpenSessionAsync(new(Workspace), Token);

        await Other.StartRunAsync(session.Id, TaskRequest.Coding(question), Token);
        await EndOfRunAsync(session.Id);
        await Other.StartRunAsync(session.Id, TaskRequest.Message("Greet Ada."), Token);

        await using var chat = ChatOf(ClientOf(Host));

        // What happened in the session before the application followed it is shown as well.
        await chat.AttachAsync(await Other.GetSessionAsync(session.Id, Token));
        await UntilAsync(() => chat.Activity == "Waiting for the model." && chat.Turns.Count == 2, "the runs of the other client");

        chat.Turns.Select(turn => (turn.Author, turn.Text, turn.Remark)).Should().Equal(
            ("console", question, "Coding task, which is no part of the conversation."), ("console", "Greet Ada.", ""));
        chat.IsRunning.Should().BeTrue();
        chat.SendCommand.CanExecute(null).Should().BeFalse();

        // The coding task is no message, so it counts neither as one nor for its cost.
        chat.Total.Should().Be("1 message");

        await chat.StopCommand.ExecuteAsync(null);
        await UntilAsync(() => outcomeOf(chat) is not null, "the end of the run");

        outcomeOf(chat)!.Title.Should().StartWith("Cancelled after");
    });

    [Fact]
    public Task Attach_Should_ReportTheActiveRun_BeforeItsEventsArrive() => Ui(async () =>
    {
        LineHandler line = new();
        var (reading, going) = line.Hold(LineHandler.To("/events"));
        var session = await Other.OpenSessionAsync(new(Workspace), Token);

        await startWithoutEndAsync(session.Id, "Greet Ada.");

        await using var chat = ChatOf(ClientOf(Host, line: line));

        chat.MessageText = question;

        var states = statesOf(chat);

        await chat.AttachAsync(await Other.GetSessionAsync(session.Id, Token));
        await reading;

        // No event came yet. The service said before that a run works, so the user can stop it, and can send nothing.
        chat.Turns.Should().BeEmpty();
        stateOf(chat).Should().Be((true, false, true));
        chat.Hint.Should().BeEmpty();
        chat.Activity.Should().Be("The agent works here already. What it did so far is being read.");

        going.SetResult();
        await UntilAsync(() => chat.Activity == "Waiting for the model.", "what the run does");

        chat.Turns.Should().ContainSingle().Which.Text.Should().Be("Greet Ada.");
        states.Should().Equal((true, false, true));
    });

    [Fact]
    public Task Attach_Should_KeepTheActiveRun_WhileEarlierRunsAreReplayed() => Ui(async () =>
    {
        LineHandler line = new();
        var (_, going) = line.Hold(LineHandler.To("/events"));
        var session = await Other.OpenSessionAsync(new(Workspace), Token);

        await runToItsEndAsync(session.Id, "Greet Ada.", ReadReadme, Answer);
        await runToItsEndAsync(session.Id, "Greet Bob.", Answer);
        await startWithoutEndAsync(session.Id, "Greet Cleo.");

        await using var chat = ChatOf(ClientOf(Host, line: line));
        List<string?> raised = [];

        chat.MessageText = question;
        chat.PropertyChanged += (_, changed) => raised.Add(changed.PropertyName);

        var states = statesOf(chat);
        var activities = activitiesOf(chat);

        await chat.AttachAsync(await Other.GetSessionAsync(session.Id, Token));
        going.SetResult();
        await UntilAsync(() => chat.Activity == "Waiting for the model.", "what the last run does");

        // The runs that ended build the chat, with their answers and with what the conversation cost.
        chat.Turns.Select(turn => (turn.Text, HasAnswer: turn.Outcome is not null)).Should().Equal(("Greet Ada.", true), ("Greet Bob.", true), ("Greet Cleo.", false));
        chat.Turns[0].StepsTitle.Should().Be("1 step");
        chat.Total.Should().Be("3 messages, unknown cost");

        // They say nothing about the one that works: not for a moment does the chat look idle, or show what an earlier run did or counted.
        states.Should().Equal((true, false, true));
        activities.Should().Equal("The agent works here already. What it did so far is being read.", "The agent started.", "Waiting for the model.");
        raised.Should().NotContain(nameof(ChatViewModel.ModelCalls)).And.NotContain(nameof(ChatViewModel.ToolCalls));
    });

    [Fact]
    public Task Attach_Should_BecomeIdle_WhenTheActiveRunEndsDuringReplay() => Ui(async () =>
    {
        LineHandler line = new();
        var (_, going) = line.Hold(LineHandler.To("/events"));
        var session = await Other.OpenSessionAsync(new(Workspace), Token);
        var asked = await startARunThatAsksAsync(session.Id, ReadReadme, Answer);

        await using var chat = ChatOf(ClientOf(Host, line: line));

        chat.MessageText = question;

        var states = statesOf(chat);

        await chat.AttachAsync(await Other.GetSessionAsync(session.Id, Token));

        // The run ends while the chat still reads how it began.
        await Other.AnswerAsync(session.Id, asked.Run, asked.Id, approved: true, Token);
        await EndOfRunAsync(session.Id);

        stateOf(chat).Should().Be((true, false, true));

        going.SetResult();
        await UntilAsync(() => outcomeOf(chat) is not null, "the end of the run");

        states.Should().Equal((true, false, true), (false, true, false));
        chat.Activity.Should().BeEmpty();
        chat.Approvals.Should().BeEmpty();
    });

    [Fact]
    public Task Attach_Should_GoOnWithTheNextRun_WhenTheActiveRunEndsDuringReplay() => Ui(async () =>
    {
        LineHandler line = new();
        var (_, going) = line.Hold(LineHandler.To("/events"));
        var session = await Other.OpenSessionAsync(new(Workspace), Token);
        var asked = await startARunThatAsksAsync(session.Id, ReadReadme, Answer);

        await using var chat = ChatOf(ClientOf(Host, line: line));

        chat.MessageText = question;

        var states = statesOf(chat);

        await chat.AttachAsync(await Other.GetSessionAsync(session.Id, Token));
        await Other.AnswerAsync(session.Id, asked.Run, asked.Id, approved: true, Token);
        await EndOfRunAsync(session.Id);
        await startWithoutEndAsync(session.Id, "Greet Bob.");

        going.SetResult();
        await UntilAsync(() => chat.Activity == "Waiting for the model." && chat.Turns.Count == 2, "what the next run does");

        states.Should().Equal((true, false, true), (false, true, false), (true, false, true));

        await chat.StopCommand.ExecuteAsync(null);

        line.Changes.Should().Equal($"POST /v1/sessions/{session.Id}/runs/run-2/stop");
    });

    [Fact]
    public Task Attach_Should_NotTreatCompletedRunsAsActive_DuringReplay() => Ui(async () =>
    {
        var session = await Other.OpenSessionAsync(new(Workspace), Token);
        var asked = await startARunThatAsksAsync(session.Id, ReadReadme, Answer);

        await Other.AnswerAsync(session.Id, asked.Run, asked.Id, approved: true, Token);
        await EndOfRunAsync(session.Id);
        await runToItsEndAsync(session.Id, "Greet Bob.", Answer);

        await using var chat = ChatOf(ClientOf(Host));

        chat.MessageText = question;

        var states = statesOf(chat);
        var activities = activitiesOf(chat);
        var requests = requestsOf(chat);

        await chat.AttachAsync(await Other.GetSessionAsync(session.Id, Token));
        await UntilAsync(() => chat.Turns.Count == 2 && outcomeOf(chat) is not null, "the runs that ended");

        // All of it is history. The user can send the next message from the beginning on, and is not asked what was answered long ago.
        states.Should().Equal((false, true, false));
        activities.Should().BeEmpty();
        requests.Should().BeEmpty();
        chat.Turns[0].AreStepsShown = true;
        chat.Turns[0].Steps.Should().ContainSingle().Which.Should().BeOfType<ToolCallViewModel>().Which.Approval.Should().Be("Approved by console");
    });

    [Fact]
    public Task Attach_Should_AskOnlyAboutTheRequestThatStillWaits() => Ui(async () =>
    {
        var session = await Other.OpenSessionAsync(new(Workspace), Token);
        var first = await startARunThatAsksAsync(session.Id, ReadReadme, ReadReadme, Answer);

        await Other.AnswerAsync(session.Id, first.Run, first.Id, approved: true, Token);
        await EventAsync(session.Id, happened => happened.Approval is { } approval && approval.Id != first.Id);

        await using var chat = ChatOf(ClientOf(Host));
        var activities = activitiesOf(chat);
        var requests = requestsOf(chat);

        await chat.AttachAsync(await Other.GetSessionAsync(session.Id, Token));
        await UntilAsync(() => chat.Approvals.Count == 1, "the request that waits");

        // The run asked twice. The first request was answered before the chat came, so it stands in the message with its answer alone.
        requests.Should().Equal("run-1-approval-2");
        activities.Should().ContainSingle(activity => activity == "Waiting for your approval.");
        chat.Turns[0].Steps[0].Should().BeOfType<ToolCallViewModel>().Which.Approval.Should().Be("Approved by console");

        await chat.Approvals[0].ApproveCommand.ExecuteAsync(null);
        await UntilAsync(() => outcomeOf(chat) is not null, "the end of the run");

        outcomeOf(chat)!.Succeeded.Should().BeTrue();
    });

    [Fact]
    public Task Attach_Should_ShowWhatWorksInEachSession_WhenTheUserGoesFromOneToAnother() => Ui(async () =>
    {
        var busy = await Other.OpenSessionAsync(new(Workspace), Token);
        var idle = await Other.OpenSessionAsync(new(folder("idle")), Token);

        await startWithoutEndAsync(busy.Id, "Greet Ada.");

        await using var chat = ChatOf(ClientOf(Host));

        chat.MessageText = question;

        var states = statesOf(chat);

        foreach (var session in new[] { busy, idle, busy })
        {
            await chat.AttachAsync(await Other.GetSessionAsync(session.Id, Token));
        }

        // While the chat leaves a session there is nothing to do in it any more, and nothing yet in the next one.
        states.Should().Equal((true, false, true), (false, false, false), (false, true, false), (false, false, false), (true, false, true));
    });

    [Fact]
    public Task Attach_Should_ForgetTheProblemOfTheConnectionBefore() => Ui(async () =>
    {
        LineHandler line = new() { Cuts = LineHandler.To("/events") };
        var session = await Other.OpenSessionAsync(new(Workspace), Token);

        await using var chat = ChatOf(ClientOf(Host, line: line));

        await chat.AttachAsync(session);
        await UntilAsync(() => chat.Workspace is null, "the loss of the connection");

        chat.Problem.Should().Be("The agent service cannot be reached.");

        line.Cuts = _ => false;
        await chat.AttachAsync(session);

        chat.Problem.Should().BeNull();
        chat.Activity.Should().BeEmpty();
        chat.Workspace.Should().Be(session.Workspace);
    });

    [Fact]
    public Task Stop_Should_StopTheRunReportedByTheSession_BeforeReplayEnds() => Ui(async () =>
    {
        const string stopping = "Stopping. The run ends at the next step of the agent.";

        LineHandler line = new();
        var (_, going) = line.Hold(LineHandler.To("/events"));
        var session = await Other.OpenSessionAsync(new(Workspace), Token);

        await runToItsEndAsync(session.Id, "Greet Ada.", ReadReadme, Answer);
        await startWithoutEndAsync(session.Id, "Greet Bob.");

        await using var chat = ChatOf(ClientOf(Host, line: line));

        await chat.AttachAsync(await Other.GetSessionAsync(session.Id, Token));

        var activities = activitiesOf(chat);

        await chat.StopCommand.ExecuteAsync(null);

        line.Changes.Should().Equal($"POST /v1/sessions/{session.Id}/runs/run-2/stop");
        (await EndOfRunAsync(session.Id, "run-2")).Status.Should().Be("cancelled");
        stateOf(chat).Should().Be((true, false, false));
        chat.Activity.Should().Be(stopping);

        going.SetResult();
        await UntilAsync(() => chat.Turns.Count == 2 && outcomeOf(chat) is not null, "the end of the run");

        // What the chat reads about both runs until then says less than that the second one stops.
        activities.Should().Equal(stopping, string.Empty);
        chat.Turns.Select(turn => turn.Outcome!.Succeeded).Should().Equal(true, false);
        stateOf(chat).Should().Be((false, false, false));
    });

    [Fact]
    public Task Stop_Should_SayNothingInAnotherSession_WhenItFails() => Ui(async () =>
    {
        LineHandler line = new() { Cuts = LineHandler.To("/stop") };
        var (leaving, going) = line.Hold(LineHandler.To("/stop"));
        var first = await Other.OpenSessionAsync(new(Workspace), Token);
        var second = await Other.OpenSessionAsync(new(folder("second")), Token);

        // Every session counts its runs from the beginning, so both of them have the same name.
        foreach (var session in new[] { first, second })
        {
            (await startWithoutEndAsync(session.Id, "Greet Ada.")).Id.Should().Be("run-1");
        }

        await using var chat = ChatOf(ClientOf(Host, line: line));

        await chat.AttachAsync(await Other.GetSessionAsync(first.Id, Token));

        var stopping = chat.StopCommand.ExecuteAsync(null);

        await leaving;
        await chat.AttachAsync(await Other.GetSessionAsync(second.Id, Token));
        await UntilAsync(() => chat.Activity == "Waiting for the model.", "the run of the other session");

        var activities = activitiesOf(chat);

        going.SetResult();
        await stopping;

        activities.Should().BeEmpty();
        stateOf(chat).Should().Be((true, false, true));
        Unreachable.Should().Equal("The agent service cannot be reached.");
    });

    [Fact]
    public Task Stop_Should_StopTheRunOfTheMessage_WhenTheChatDidNotReadTheOnesBeforeIt() => Ui(async () =>
    {
        LineHandler line = new();
        var (_, going) = line.Hold(LineHandler.To("/events"));
        var session = await Other.OpenSessionAsync(new(Workspace), Token);

        await using var chat = ChatOf(ClientOf(Host, line: line));

        await chat.AttachAsync(session);

        // Another client is faster, and its run ends before the message of the user arrives. The chat learns of neither yet.
        await runToItsEndAsync(session.Id, "Greet Ada.", Answer);

        Models.Enqueue(new ScriptedModel(ScriptedModel.Forever));
        chat.MessageText = question;
        await chat.SendCommand.ExecuteAsync(null);
        chat.MessageText = "And in Persian?";

        stateOf(chat).Should().Be((true, false, true));

        var states = statesOf(chat);

        going.SetResult();
        await UntilAsync(() => chat.Activity == "Waiting for the model." && chat.Turns.Count == 2, "the run of the message");

        chat.Turns.Select(turn => turn.Text).Should().Equal("Greet Ada.", question);
        states.Should().Equal((true, false, true));

        await chat.StopCommand.ExecuteAsync(null);

        line.Changes[^1].Should().Be($"POST /v1/sessions/{session.Id}/runs/run-2/stop");
    });

    [Fact]
    public Task Send_Should_KeepTheMessageOnItsWay_WhileEarlierRunsAreReplayed() => Ui(async () =>
    {
        LineHandler line = new();
        var (_, reading) = line.Hold(LineHandler.To("/events"));
        var session = await Other.OpenSessionAsync(new(Workspace), Token);

        await runToItsEndAsync(session.Id, "Greet Ada.", Answer);

        await using var chat = ChatOf(ClientOf(Host, line: line));

        await chat.AttachAsync(await Other.GetSessionAsync(session.Id, Token));

        var (leaving, going) = line.Hold(LineHandler.To("/runs"));

        Models.Enqueue(new ScriptedModel(ScriptedModel.Forever));
        chat.MessageText = question;

        var sending = chat.SendCommand.ExecuteAsync(null);
        var states = statesOf(chat);

        chat.MessageText = "And in Persian?";
        await leaving;

        // The chat reads now that the run before the message ended, which says nothing about the message.
        reading.SetResult();
        await UntilAsync(() => outcomeOf(chat) is not null, "the run before the message");

        stateOf(chat).Should().Be((true, false, false));

        going.SetResult();
        await sending;

        states.Should().Equal((true, false, false), (true, false, true));
    });

    [Fact]
    public Task Send_Should_LeaveTheChatIdle_WhenTheRunEndedBeforeTheServiceAnsweredTheMessage() => Ui(async () =>
    {
        TaskCompletionSource release = new();
        LineHandler line = new() { Holds = LineHandler.To("/runs"), HoldsAnswers = true, Release = release.Task };

        Models.Enqueue(new ScriptedModel(Answer));

        await using var chat = ChatOf(ClientOf(Host, line: line));

        await chat.AttachAsync(await Other.OpenSessionAsync(new(Workspace), Token));
        chat.MessageText = question;

        var sending = chat.SendCommand.ExecuteAsync(null);

        chat.MessageText = "And in Persian?";
        await UntilAsync(() => outcomeOf(chat) is not null, "the end of the run");

        // The run is over. The answer to the message still comes, and only then can the next one be sent.
        stateOf(chat).Should().Be((true, false, false));

        release.SetResult();
        await sending;

        stateOf(chat).Should().Be((false, true, false));
        chat.Activity.Should().BeEmpty();
    });

    [Fact]
    public Task Send_Should_ChangeNoChoiceInAnotherSession_WhenItIsAnsweredThere() => Ui(async () =>
    {
        LineHandler line = new();
        var (leaving, going) = line.Hold(LineHandler.To("/runs"));
        var first = await Other.OpenSessionAsync(new(Workspace), Token);
        var second = await Other.OpenSessionAsync(new(folder("second")), Token);

        Models.Enqueue(new ScriptedModel(Answer));

        await using var chat = ChatOf(ClientOf(Host, line: line));

        await chat.AttachAsync(first);
        chat.MessageText = question;
        chat.StartsConversation = true;

        var sending = chat.SendCommand.ExecuteAsync(null);

        await leaving;

        var attaching = chat.AttachAsync(second);

        await UntilAsync(() => chat.Workspace == second.Workspace, "the other session");

        chat.StartsConversation = true;
        going.SetResult();
        await sending;
        await attaching;

        // The message was sent in the first session, and what the user chose since then is about the second one.
        chat.MessageText.Should().BeEmpty();
        chat.StartsConversation.Should().BeTrue();
        chat.IsRunning.Should().BeFalse();
        (await Other.GetSessionAsync(first.Id, Token)).Runs.Should().ContainSingle();
        (await Other.GetSessionAsync(second.Id, Token)).Runs.Should().BeEmpty();
    });

    [Fact]
    public Task Approval_Should_BeAnsweredInItsSession_WhenTheChatShowsAnotherOneByThen() => Ui(async () =>
    {
        var first = await Other.OpenSessionAsync(new(Workspace), Token);
        var second = await Other.OpenSessionAsync(new(folder("second")), Token);

        await startARunThatAsksAsync(first.Id, ReadReadme, Answer);

        await using var chat = ChatOf(ClientOf(Host));

        await chat.AttachAsync(await Other.GetSessionAsync(first.Id, Token));
        await UntilAsync(() => chat.Approvals.Count == 1, "the request for approval");

        var approval = chat.Approvals[0];

        await chat.AttachAsync(second);
        await approval.ApproveCommand.ExecuteAsync(null);

        chat.Problem.Should().BeNull();
        (await EndOfRunAsync(first.Id)).Status.Should().Be("succeeded");
    });

    [Fact]
    public Task Chat_Should_LeaveTheSession_WhenAnotherClientClosesIt() => Ui(async () =>
    {
        var session = await Other.OpenSessionAsync(new(Workspace), Token);

        await using var chat = ChatOf(ClientOf(Host));

        await chat.AttachAsync(session);
        chat.MessageText = question;
        await Other.CloseSessionAsync(session.Id, Token);
        await UntilAsync(() => chat.Workspace is null, "the end of the session");

        chat.Activity.Should().Be("The session was closed in the agent service.");
        chat.SendCommand.CanExecute(null).Should().BeFalse();
        chat.Settings.Should().BeNull();
        chat.Problem.Should().BeNull();
        Unreachable.Should().BeEmpty();
    });

    [Fact]
    public Task Chat_Should_SayThatTheConnectionIsLost_WhenTheEventsCannotBeFollowed() => Ui(async () =>
    {
        await using var chat = ChatOf(UnreachableClient());

        await chat.AttachAsync(new("session-1", Workspace, null, 0, []));
        await UntilAsync(() => chat.Workspace is null, "the loss of the connection");

        chat.Activity.Should().Be("The connection to the agent service is lost.");
        chat.Problem.Should().Be("The agent service cannot be reached.");

        // The settings of the session could not be read either.
        Unreachable.Should().Equal("The agent service cannot be reached.", "The agent service cannot be reached.");
    });

    [Fact]
    public Task Detach_Should_StopFollowingTheSession_AndKeepWhatWasSaid() => Ui(async () =>
    {
        Models.Enqueue(new ScriptedModel(Answer));

        var session = await Other.OpenSessionAsync(new(Workspace), Token);
        var chat = ChatOf(ClientOf(Host));

        await chat.AttachAsync(session);
        chat.MessageText = question;
        await chat.SendCommand.ExecuteAsync(null);
        await UntilAsync(() => outcomeOf(chat) is not null, "the end of the run");
        chat.StartsConversation = true;
        await chat.DetachAsync();

        chat.Workspace.Should().BeNull();
        chat.Activity.Should().BeEmpty();
        outcomeOf(chat).Should().NotBeNull();
        chat.SendCommand.CanExecute(null).Should().BeFalse();

        // A chat that follows nothing has nothing to leave, and a chat that follows another session starts with an empty display.
        var elsewhere = Directory.CreateDirectory(Path.Combine(Root, "elsewhere")).FullName;

        await chat.DetachAsync();
        await chat.AttachAsync(await Other.OpenSessionAsync(new(elsewhere), Token));

        chat.Workspace.Should().Be(elsewhere);
        chat.Turns.Should().BeEmpty();
        chat.HasConversation.Should().BeFalse();
        chat.StartsConversation.Should().BeFalse();
        (chat.ModelCalls, chat.Iteration).Should().Be((0, 0));

        await chat.DisposeAsync();

        chat.Workspace.Should().BeNull();
    });

    [Fact]
    public Task Attach_Should_FollowTheLastSession_WhenTheApplicationChoosesAnotherOneWhileTheChatLeavesTheOneBefore() => Ui(async () =>
    {
        Models.Enqueue(new ScriptedModel(Answer));
        Models.Enqueue(new ScriptedModel(Answer));

        var first = await Other.OpenSessionAsync(new(Workspace), Token);
        var second = await Other.OpenSessionAsync(new(folder("second")), Token);
        var third = await Other.OpenSessionAsync(new(folder("third")), Token);

        await using var chat = ChatOf(ClientOf(Host));

        await chat.AttachAsync(first);

        var replaced = chat.AttachAsync(second);

        await chat.AttachAsync(third);
        await UntilAsync(() => replaced.IsCompleted, "the end of the change that was replaced");

        chat.Workspace.Should().Be(third.Workspace);
        chat.Settings!.Permission!.Name.Should().Be("readOnly");

        // What happens in the session that was replaced is not shown.
        await Other.StartRunAsync(second.Id, TaskRequest.Message("Greet Ada."), Token);
        await EndOfRunAsync(second.Id);
        await Other.StartRunAsync(third.Id, TaskRequest.Message(question), Token);
        await UntilAsync(() => outcomeOf(chat) is not null, "the end of the run");

        chat.Turns.Should().ContainSingle().Which.Text.Should().Be(question);
    });

    [Fact]
    public Task Dispose_Should_LetTheChatFollowNothingAnyMore_AlsoWhenItChangesTheSessionAtThisMoment() => Ui(async () =>
    {
        var first = await Other.OpenSessionAsync(new(Workspace), Token);
        var second = await Other.OpenSessionAsync(new(folder("second")), Token);
        var chat = ChatOf(ClientOf(Host));

        await chat.AttachAsync(first);

        var attaching = chat.AttachAsync(second);

        await chat.DisposeAsync();
        await attaching;

        chat.Workspace.Should().BeNull();
        chat.Settings.Should().BeNull();
        chat.SendCommand.CanExecute(null).Should().BeFalse();
    });

    [Fact]
    public Task Detach_Should_ShowThatNothingWorksAnyMore() => Ui(async () =>
    {
        await using var chat = ChatOf(UnreachableClient(patient: true));

        await chat.AttachAsync(new("session-1", Workspace, null, 0, []));
        chat.Apply(Events.Started("run-1"));
        chat.Apply(Events.CallStarted(Events.Call("read_file")));
        chat.Apply(Events.Requested("run-1-approval-1"));
        await chat.DetachAsync();

        chat.IsRunning.Should().BeFalse();
        chat.Approvals.Should().BeEmpty();
        chat.Turns[0].Steps.Should().ContainSingle().Which.Should().BeOfType<ToolCallViewModel>().Which.State.Should().Be(ToolCallState.Stopped);
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Detach_Should_OfferNothingInTheSession_FromItsBeginningOn(bool works) => Ui(async () =>
    {
        await using var chat = await followingAsync();

        chat.MessageText = question;

        if (works)
        {
            chat.Apply(Events.Started("run-1"));
        }

        stateOf(chat).Should().Be((works, !works, works));

        var states = statesOf(chat);
        var detaching = chat.DetachAsync();

        stateOf(chat).Should().Be((false, false, false));

        // An event that was on its way already brings nothing back.
        chat.Apply(Events.Started("run-2"));
        await detaching;

        states.Should().Equal((false, false, false));
    });

    [Fact]
    public Task Commands_Should_SayThatTheServiceCannotBeReached() => Ui(async () =>
    {
        await using var chat = ChatOf(UnreachableClient(patient: true));

        await chat.AttachAsync(new("session-1", Workspace, null, 0, []));
        Unreachable.Clear();
        chat.MessageText = question;
        await chat.SendCommand.ExecuteAsync(null);

        chat.Problem.Should().Be("The agent service cannot be reached.");
        chat.IsRunning.Should().BeFalse();
        chat.MessageText.Should().Be(question);
        Unreachable.Should().Equal("The agent service cannot be reached.");

        chat.Apply(Events.Started("run-1"));
        chat.Apply(Events.Requested("run-1-approval-1"));
        await chat.Approvals[0].ApproveCommand.ExecuteAsync(null);

        // An answer that did not arrive decided nothing, so the request still waits.
        chat.Approvals.Should().ContainSingle();
        Unreachable.Should().HaveCount(2);

        await chat.StopCommand.ExecuteAsync(null);

        chat.StopCommand.CanExecute(null).Should().BeTrue();
        chat.Activity.Should().Be("The run could not be stopped.");
        Unreachable.Should().HaveCount(3);
    });

    [Fact]
    public Task Commands_Should_CountARunAsWorkingOrAsStopping_WhileTheirRequestIsOnItsWay() => Ui(async () =>
    {
        GatedHandler handler = new();

        await using var chat = ChatOf(UnreachableClient(patient: true, handler));

        await chat.AttachAsync(new("session-1", Workspace, null, 0, []));
        chat.MessageText = question;

        var sending = chat.SendCommand.ExecuteAsync(null);

        // The message is on its way. Until the service reports the run or refuses it, the run counts as working, and no second one is started.
        chat.IsRunning.Should().BeTrue();
        chat.SendCommand.CanExecute(null).Should().BeFalse();

        handler.Release();
        await sending;

        chat.IsRunning.Should().BeFalse();
        chat.SendCommand.CanExecute(null).Should().BeTrue();

        chat.Apply(Events.Started("run-1"));

        var stopping = chat.StopCommand.ExecuteAsync(null);

        // A run that was asked to stop is not asked a second time, and what it still does does not hide that it stops.
        chat.StopCommand.CanExecute(null).Should().BeFalse();
        chat.Activity.Should().Be("Stopping. The run ends at the next step of the agent.");
        chat.Apply(Events.CallStarted(Events.Call("read_file")));
        chat.Activity.Should().Be("Stopping. The run ends at the next step of the agent.");

        // It ended before the service could be asked, so there is nothing left that could not be stopped.
        chat.Apply(Events.Ended("run-1", new("succeeded", Answer, 1, null)));
        handler.Release();
        await stopping;

        chat.Activity.Should().BeEmpty();
        chat.StopCommand.CanExecute(null).Should().BeFalse();
    });

    [Fact]
    public Task Approval_Should_ShowWhatTheServiceRefused_WhenItKnowsNoSuchRequest() => Ui(async () =>
    {
        var session = await Other.OpenSessionAsync(new(Workspace), Token);

        await using var chat = ChatOf(ClientOf(Host));

        await chat.AttachAsync(session);
        chat.Apply(Events.Started("run-1"));
        chat.Apply(Events.Requested("run-1-approval-1"));
        await chat.Approvals[0].ApproveCommand.ExecuteAsync(null);

        chat.Problem.Should().Be($"The session '{session.Id}' has no run 'run-1'.");
        chat.Approvals.Should().ContainSingle();
        Unreachable.Should().BeEmpty();
    });

    [Fact]
    public Task Apply_Should_ShowWhatTheAgentCounted_AndWhatItDoes() => Ui(async () =>
    {
        await using var chat = await followingAsync();

        chat.Apply(Events.Started("run-1"));

        chat.IsRunning.Should().BeTrue();
        chat.Activity.Should().Be("The agent started.");

        chat.Apply(Events.Reported("runStarted", question, 0, new(0, 0, 0, 0)));
        chat.Apply(Events.Reported("modelRequested", "2 messages", 1, new(0, 0, 0, 0)));

        chat.Activity.Should().Be("Waiting for the model.");

        chat.Apply(Events.Reported("modelRetried", "The call failed with the status 503 and is tried again.", 1, new(0, 1, 0, 0)));
        chat.Apply(Events.Reported("modelResponded", "Finish reason: Stop", 1, new(1, 1, 0, 0)));
        chat.Apply(Events.CallStarted(Events.Call("write_file", """{"path":"NOTES.md"}""")));

        chat.Activity.Should().Be("Write file: NOTES.md");
        (chat.ModelCalls, chat.Retries, chat.ToolCalls, chat.Denials).Should().Be((1, 1, 0, 0));

        chat.Apply(Events.CallStarted(Events.Call("git", "{}", "call-1-2")));

        chat.Activity.Should().Be("Git");

        chat.Apply(Events.Reported("warning", "The answer names no tool.", 2, new(2, 1, 1, 1)));

        (chat.ModelCalls, chat.Retries, chat.ToolCalls, chat.Denials).Should().Be((2, 1, 1, 1));

        // An event of a part of the agent that nobody counts carries no counts, and changes none on the screen.
        chat.Apply(Events.Reported("knowledgeContextProvided", "2 sections", 2));

        (chat.ModelCalls, chat.Retries, chat.ToolCalls, chat.Denials).Should().Be((2, 1, 1, 1));

        // Two calls of a review came with the last events, which nothing else told.
        chat.Apply(Events.Reported("usageReported", "4 model calls", 3, new(4, 1, 1, 1)));

        chat.ModelCalls.Should().Be(4);
        chat.Iteration.Should().Be(3);

        // The next run counts from the beginning.
        chat.Apply(Events.Ended("run-1", new("succeeded", Answer, 3, null)));
        chat.Apply(Events.Started("run-2"));

        (chat.ModelCalls, chat.Retries, chat.ToolCalls, chat.Denials, chat.Iteration).Should().Be((0, 0, 0, 0, 0));
    });

    [Fact]
    public Task Apply_Should_ShowTheRequestsForApproval_UntilTheyAreDecided_OrTheirRunEnded() => Ui(async () =>
    {
        await using var chat = await followingAsync();

        chat.Apply(Events.Started("run-1"));
        chat.Apply(Events.CallStarted(Events.Call("read_file")));

        foreach (var number in Enumerable.Range(1, 4))
        {
            chat.Apply(Events.Requested($"run-1-approval-{number}", number == 1 ? "read_file" : "write_file", number == 1 ? Events.Moment.AddMinutes(10) : null));
        }

        chat.Approvals.Select(approval => approval.Waits).Should().StartWith(
            [$"Without an answer it counts as denied at {Wording.TimeOf(Events.Moment.AddMinutes(10))}.", "It waits for an answer until the run stops."]);
        chat.Activity.Should().Be("Waiting for your approval.");

        chat.Apply(Events.Answered("run-1-approval-1", approved: true, "console"));
        chat.Apply(Events.Answered("run-1-approval-2", approved: false));
        chat.Apply(Events.Expired("run-1-approval-3"));

        // A request that is not on the screen any more is decided without a change of the list.
        chat.Apply(Events.Answered("run-1-approval-9", approved: true, "console"));

        chat.Approvals.Select(approval => approval.Id).Should().Equal("run-1-approval-4");
        chat.Activity.Should().Be("Waiting for your approval.");
        chat.Turns[0].Steps[0].Should().BeOfType<ToolCallViewModel>().Which.Approval.Should().Be("Approved by console");
        chat.Turns[0].Steps.OfType<NoticeStep>().Select(notice => (notice.Title, notice.Text)).Should().Equal(
            ("Denied by you", "Write file"), ("Not answered in time", "Write file"));

        chat.Apply(Events.Ended("run-1", new("failed", "The model gave no answer.", 2, null)));

        chat.Approvals.Should().BeEmpty();
        chat.IsRunning.Should().BeFalse();
        outcomeOf(chat)!.Title.Should().Be("Failed after 2 iterations");
    });

    [Fact]
    public Task Apply_Should_SayThatTheAgentGoesOn_WhenTheLastRequestIsDecided() => Ui(async () =>
    {
        await using var chat = await followingAsync();

        chat.Apply(Events.Started("run-1"));
        chat.Apply(Events.Requested("run-1-approval-1"));
        chat.Apply(Events.Answered("run-1-approval-1", approved: true));

        chat.Activity.Should().Be("The agent goes on.");
    });

    [Fact]
    public Task Apply_Should_AddUpWhatTheConversationCosts() => Ui(async () =>
    {
        await using var chat = await followingAsync();

        run("run-1", conversation: 1, 0.01m);
        run("run-2", conversation: 1, 0.0023m);

        chat.Total.Should().Be("2 messages, 0.0123 USD");

        // A task that is no message changes nothing.
        chat.Apply(Events.Started("run-3", new TaskInfo("coding", question, "general", "", "")));
        chat.Apply(Events.Ended("run-3", new("succeeded", Answer, 1, Events.UsageOf(0.5m))));

        chat.Total.Should().Be("2 messages, 0.0123 USD");

        run("run-4", conversation: 2, 0.25m);

        chat.Total.Should().Be("1 message, 0.25 USD");

        void run(string id, int conversation, decimal cost)
        {
            chat.Apply(Events.Started(id, conversation));
            chat.Apply(Events.Ended(id, new("succeeded", Answer, 1, Events.UsageOf(cost))));
        }
    });

    [Fact]
    public Task Apply_Should_LeaveOutTheOldestMessagesOfALongSession() => Ui(async () =>
    {
        await using var chat = await followingAsync(maxTurns: 2);

        chat.DroppedTurns.Should().BeEmpty();

        foreach (var number in Enumerable.Range(1, 3))
        {
            chat.Apply(Events.Started($"run-{number}"));
            chat.Apply(Events.Ended($"run-{number}", new("succeeded", Answer, 1, null)));
        }

        // An event of a type that a later version of the protocol added is left out.
        chat.Apply(new() { Sequence = 9, Type = "session.renamed", Time = Events.Moment, Run = "run-3" });

        chat.Turns.Select(turn => turn.Run).Should().Equal("run-2", "run-3");
        chat.DroppedTurns.Should().Be("1 earlier message left out.");
        chat.Total.Should().StartWith("3 messages");
    });

    [Fact]
    public void Message_Should_BeReadInTheDirectionOfItsScript()
    {
        var chat = ChatOf(UnreachableClient());
        List<string?> raised = [];

        chat.PropertyChanged += (_, changed) => raised.Add(changed.PropertyName);
        chat.IsMessageRightToLeft.Should().BeFalse();
        chat.MessageText = "\u0633\u0644\u0627\u0645";

        chat.IsMessageRightToLeft.Should().BeTrue();
        raised.Should().Contain(nameof(ChatViewModel.IsMessageRightToLeft));
    }

    [Fact]
    public async Task Chat_Should_NeedAClient_AnOrderOfItsRequests_AndASessionToFollow()
    {
        var withoutClient = () => new ChatViewModel(null!, new(), Unreachable.Add);
        var withoutOrder = () => new ChatViewModel(UnreachableClient(), null!, Unreachable.Add);
        var withoutSession = () => ChatOf(UnreachableClient()).AttachAsync(null!);

        withoutClient.Should().Throw<ArgumentNullException>();
        withoutOrder.Should().Throw<ArgumentNullException>();
        await withoutSession.Should().ThrowAsync<ArgumentNullException>();
    }

    private static RunOutcome? outcomeOf(ChatViewModel chat) => chat.Turns.LastOrDefault()?.Outcome;

    // What the user finds in the chat: whether something works there, and whether he can send his message and stop the run.
    private static (bool IsRunning, bool CanSend, bool CanStop) stateOf(ChatViewModel chat) =>
        (chat.IsRunning, chat.SendCommand.CanExecute(null), chat.StopCommand.CanExecute(null));

    // Takes down every state from now on, one after the other. The chat is asked whenever it says that something changed, as its view asks it,
    // so a state is not missed that lasts for a moment only.
    private static List<(bool IsRunning, bool CanSend, bool CanStop)> statesOf(ChatViewModel chat)
    {
        List<(bool IsRunning, bool CanSend, bool CanStop)> states = [];

        chat.PropertyChanged += (_, _) => take();
        chat.SendCommand.CanExecuteChanged += (_, _) => take();
        chat.StopCommand.CanExecuteChanged += (_, _) => take();
        chat.Turns.CollectionChanged += (_, _) => take();
        chat.Approvals.CollectionChanged += (_, _) => take();

        return states;

        void take()
        {
            var state = stateOf(chat);

            if (states.Count == 0 || states[^1] != state)
            {
                states.Add(state);
            }
        }
    }

    // Takes down everything that the chat says about what the agent does from now on.
    private static List<string> activitiesOf(ChatViewModel chat)
    {
        List<string> activities = [];

        chat.PropertyChanged += (_, changed) =>
        {
            if (changed.PropertyName == nameof(ChatViewModel.Activity))
            {
                activities.Add(chat.Activity);
            }
        };

        return activities;
    }

    // Takes down every request for approval that the chat shows from now on, also one that it shows for a moment only.
    private static List<string> requestsOf(ChatViewModel chat)
    {
        List<string> requests = [];

        chat.Approvals.CollectionChanged += (_, changed) => requests.AddRange(changed.NewItems?.Cast<ApprovalViewModel>().Select(approval => approval.Id) ?? []);

        return requests;
    }

    private string folder(string name) => Directory.CreateDirectory(Path.Combine(Root, name)).FullName;

    // A chat that follows a session whose events come from the test alone.
    private async Task<ChatViewModel> followingAsync(int maxTurns = 100)
    {
        ChatViewModel chat = new(UnreachableClient(patient: true), new(), Unreachable.Add) { MaxTurns = maxTurns };

        await chat.AttachAsync(new("session-1", Workspace, null, 0, []));

        return chat;
    }

    // Lets another client send a message, and waits until the agent answered it.
    private async Task runToItsEndAsync(string session, string message, params object[] steps)
    {
        Models.Enqueue(new ScriptedModel(steps));

        var run = await Other.StartRunAsync(session, TaskRequest.Message(message), Token);

        await EndOfRunAsync(session, run.Id);
    }

    // Lets another client send a message on which the agent works until somebody stops it.
    private Task<RunInfo> startWithoutEndAsync(string session, string message)
    {
        Models.Enqueue(new ScriptedModel(ScriptedModel.Forever));

        return Other.StartRunAsync(session, TaskRequest.Message(message), Token);
    }

    // Lets another client start a run that asks before it reads a file, and waits for its request.
    private async Task<ApprovalInfo> startARunThatAsksAsync(string session, params object[] steps)
    {
        await AskBeforeReadingAsync();
        Models.Enqueue(new ScriptedModel(steps));
        await Other.StartRunAsync(session, TaskRequest.Message("Greet Ada."), Token);

        return (await EventAsync(session, happened => happened.Approval is not null)).Approval!;
    }

    private Task<SettingsInfo> askBeforeWritingAsync() =>
        Other.ChangeSettingsAsync(JsonNode.Parse("""{ "maxIterations": 2, "permissions": { "mode": "default", "rules": [] } }""")!.AsObject(), Token);
}
