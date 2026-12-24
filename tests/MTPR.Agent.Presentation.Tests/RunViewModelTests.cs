using System.Text.Json.Nodes;
using MTPR.Agent.Client;
using MTPR.Agent.Presentation.Tests.TestDoubles;

namespace MTPR.Agent.Presentation.Tests;

public sealed class RunViewModelTests : PresentationTest
{
    private const string task = "What does the sample do?";

    private static readonly DateTimeOffset moment = new(2026, 3, 4, 5, 6, 7, TimeSpan.Zero);

    [Fact]
    public Task Run_Should_ShowLiveWhatItDoes_AndHowItEnded() => Ui(async () =>
    {
        Models.Enqueue(new ScriptedModel(ReadReadme, Answer));

        var session = await Other.OpenSessionAsync(new(Workspace), Token);

        await using var view = RunOf(ClientOf(Host));

        // Without a session and without a task nothing can start.
        view.StartCommand.CanExecute(null).Should().BeFalse();

        await view.AttachAsync(session);

        view.Workspace.Should().Be(session.Workspace);
        view.StartCommand.CanExecute(null).Should().BeFalse();

        view.TaskText = task;

        view.TaskText.Should().Be(task);
        view.StartCommand.CanExecute(null).Should().BeTrue();
        view.StopCommand.CanExecute(null).Should().BeFalse();

        await view.StartCommand.ExecuteAsync(null);
        await UntilAsync(() => view.Outcome is not null, "the end of the run");

        view.Problem.Should().BeNull();
        view.IsRunning.Should().BeFalse();
        view.Activity.Should().BeEmpty();
        view.ModelCalls.Should().Be(2);
        view.ToolCalls.Should().Be(1);
        view.Denials.Should().Be(0);
        view.Retries.Should().Be(0);
        view.Iteration.Should().Be(2);
        view.Approvals.Should().BeEmpty();

        view.Events[0].Should().BeEquivalentTo(new { Step = "", Kind = "Run started", Text = $"run-1 by desktop: {task}", IsProblem = false });
        view.Events.Select(line => line.Kind).Should()
            .ContainInOrder("Run started", "Model requested", "Model responded", "Tool started", "Tool completed", "Model requested", "Model responded", "Run ended")
            .And.NotContain(["Run completed", "Usage reported"]);
        view.Events.Single(line => line.Kind == "Tool started").Should().Match<EventLine>(line => line.Step == "1" && line.Text.StartsWith("read_file", StringComparison.Ordinal));
        view.Events.Should().OnlyContain(line => !line.IsProblem && line.Time.Length == 8);
        view.Events[^1].Text.Should().Be("Succeeded after 2 iterations");

        view.Outcome!.Title.Should().Be("Succeeded after 2 iterations");
        view.Outcome.Succeeded.Should().BeTrue();
        view.Outcome.Summary.Should().Be(Answer);
        view.Outcome.Cost.Should().Be("Unknown: the settings give no price for the model");
        view.Outcome.Usage.Should().StartWith(["2 model calls, 0 retried", "20 prompt tokens and 10 completion tokens", "1 tool call, 0 commands"]);

        // The next run starts with a display of its own.
        var first = view.Outcome;

        Models.Enqueue(new ScriptedModel(Answer));
        view.StartCommand.CanExecute(null).Should().BeTrue();

        await view.StartCommand.ExecuteAsync(null);
        await UntilAsync(() => view.Outcome is not null && !ReferenceEquals(view.Outcome, first), "the end of the second run");

        view.ModelCalls.Should().Be(1);
        view.ToolCalls.Should().Be(0);
        view.Events[0].Text.Should().StartWith("run-2 by desktop");
        view.Outcome!.Title.Should().Be("Succeeded after 1 iteration");
    });

    [Fact]
    public Task Stop_Should_EndTheRunAsCancelled() => Ui(async () =>
    {
        Models.Enqueue(new ScriptedModel(ScriptedModel.Forever));

        var session = await Other.OpenSessionAsync(new(Workspace), Token);

        await using var view = RunOf(ClientOf(Host));

        await view.AttachAsync(session);
        view.TaskText = task;
        await view.StartCommand.ExecuteAsync(null);

        // The run counts as working from the moment the user started it, so no second one can be started.
        view.IsRunning.Should().BeTrue();
        view.StartCommand.CanExecute(null).Should().BeFalse();

        await UntilAsync(() => view.Activity == "Waiting for the model.", "the call of the model");

        // The call was made and not answered, so it is not counted yet.
        view.ModelCalls.Should().Be(0);
        view.StopCommand.CanExecute(null).Should().BeTrue();

        await view.StopCommand.ExecuteAsync(null);

        view.StopCommand.CanExecute(null).Should().BeFalse();

        await UntilAsync(() => view.Outcome is not null, "the end of the run");

        view.Outcome!.Title.Should().StartWith("Cancelled after");
        view.Outcome.Succeeded.Should().BeFalse();
        view.Events[^1].Should().Match<EventLine>(line => line.Kind == "Run ended" && line.IsProblem);
        view.IsRunning.Should().BeFalse();
        view.Activity.Should().BeEmpty();
        view.StartCommand.CanExecute(null).Should().BeTrue();
    });

    [Fact]
    public Task Start_Should_ShowWhatTheServiceRefused() => Ui(async () =>
    {
        var invalid = Path.Combine(Root, "invalid.json");

        await File.WriteAllTextAsync(invalid, """{ "maxIterations": 0 }""", Token);

        var host = await StartAsync(OptionsOf("invalid") with { SettingsFiles = [SettingsFile, invalid] });
        var client = ClientOf(host);
        var session = await client.OpenSessionAsync(new(Workspace), Token);

        await using var view = RunOf(client);

        Models.Enqueue(new ScriptedModel(Answer));
        await view.AttachAsync(session);
        view.TaskText = task;
        await view.StartCommand.ExecuteAsync(null);

        view.Problem.Should().StartWith("The configuration of the agent is not valid.");
        view.IsRunning.Should().BeFalse();
        view.StartCommand.CanExecute(null).Should().BeTrue();
        view.Outcome.Should().BeNull();

        // The service answered, so the connection is not lost.
        Unreachable.Should().BeEmpty();
    });

    [Fact]
    public Task Approval_Should_WaitForTheAnswerOfTheUser_AndTheRunShouldGoOnWhenItIsApproved() => Ui(async () =>
    {
        await AskBeforeReadingAsync();
        Models.Enqueue(new ScriptedModel(ReadReadme, Answer));

        var session = await Other.OpenSessionAsync(new(Workspace), Token);

        await using var view = RunOf(ClientOf(Host));

        await view.AttachAsync(session);
        view.TaskText = "Read the README.";
        await view.StartCommand.ExecuteAsync(null);
        await UntilAsync(() => view.Approvals.Count == 1, "the request for approval");

        var approval = view.Approvals[0];

        approval.Id.Should().Be("run-1-approval-1");
        approval.Run.Should().Be("run-1");
        approval.Action.Should().Be("read_file");
        approval.Details.Should().Contain("README.md");
        approval.Waits.Should().MatchRegex("^Without an answer it counts as denied at [0-9]{2}:[0-9]{2}:[0-9]{2}\\.$");
        view.Activity.Should().Be("Waiting for your approval.");
        view.IsRunning.Should().BeTrue();

        await approval.ApproveCommand.ExecuteAsync(null);

        view.Approvals.Should().BeEmpty();

        await UntilAsync(() => view.Outcome is not null, "the end of the run");

        view.Outcome!.Succeeded.Should().BeTrue();
        view.Denials.Should().Be(0);
        view.Events.Single(line => line.Kind == "Approval requested").Text.Should().StartWith("read_file: ");
        view.Events.Single(line => line.Kind == "Approval decided").Should()
            .BeEquivalentTo(new { Text = "run-1-approval-1: Approved by desktop.", IsProblem = false, Step = "" });
    });

    [Fact]
    public Task Approval_Should_StopTheCall_WhenTheUserDeniesIt() => Ui(async () =>
    {
        await AskBeforeReadingAsync();
        Models.Enqueue(new ScriptedModel(ReadReadme, Answer));

        var session = await Other.OpenSessionAsync(new(Workspace), Token);

        await using var view = RunOf(ClientOf(Host));

        await view.AttachAsync(session);
        view.TaskText = "Read the README.";
        await view.StartCommand.ExecuteAsync(null);
        await UntilAsync(() => view.Approvals.Count == 1, "the request for approval");
        await view.Approvals[0].DenyCommand.ExecuteAsync(null);
        await UntilAsync(() => view.Outcome is not null, "the end of the run");

        view.Denials.Should().Be(1);
        view.Events.Single(line => line.Kind == "Approval decided").Should()
            .BeEquivalentTo(new { Text = "run-1-approval-1: Denied by desktop.", IsProblem = true });
        view.Events.Single(line => line.Kind == "Permission denied").IsProblem.Should().BeTrue();
    });

    [Fact]
    public Task Denials_Should_CountACallThatTheUserDenied_WhenTheToolItselfAsked() => Ui(async () =>
    {
        await Other.ChangeSettingsAsync(
            JsonNode.Parse("""{ "maxIterations": 1, "permissions": { "mode": "default", "rules": [] } }""")!.AsObject(),
            Token);
        Models.Enqueue(new ScriptedModel(ScriptedModel.ToolCall("write_file", """{"path":"NOTES.md","content":"A note."}""")));

        var session = await Other.OpenSessionAsync(new(Workspace), Token);

        await using var view = RunOf(ClientOf(Host));

        await view.AttachAsync(session);
        view.TaskText = "Write a note.";
        await view.StartCommand.ExecuteAsync(null);
        await UntilAsync(() => view.Approvals.Count == 1, "the request for approval");
        await view.Approvals[0].DenyCommand.ExecuteAsync(null);
        await UntilAsync(() => view.Outcome is not null, "the end of the run");

        // The permissions leave the question to the tool, so no event says that they denied the call. The agent counts it as denied all the same.
        view.Events.Should().NotContain(line => line.Kind == "Permission denied");
        view.Denials.Should().Be(1);
        view.ToolCalls.Should().Be(1);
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

        var session = await Other.OpenSessionAsync(new(Workspace), Token);

        await using var view = RunOf(ClientOf(Host));

        await view.AttachAsync(session);
        view.TaskText = "Verify the change.";
        await view.StartCommand.ExecuteAsync(null);
        await UntilAsync(() => view.Outcome is not null, "the end of the run");

        // Three calls have the events of a call. The agent counts two of them, because the steps of verify_change count and its own call does not.
        view.Events.Where(line => line.Kind == "Tool started").Select(line => line.Text).Should().Equal(
            "verify_change (call-1-1)", "build_project (call-1-1.1)", "read_file (call-1-2)");
        view.ToolCalls.Should().Be(2);
        view.Outcome!.Usage.Should().Contain("2 tool calls, 0 commands");
    });

    [Fact]
    public Task Approval_Should_TakeTheAnswerOfAnotherClient_WhenThatOneCameFirst() => Ui(async () =>
    {
        await AskBeforeReadingAsync();
        Models.Enqueue(new ScriptedModel(ReadReadme, Answer));

        var session = await Other.OpenSessionAsync(new(Workspace), Token);

        await using var view = RunOf(ClientOf(Host));

        await view.AttachAsync(session);
        view.TaskText = "Read the README.";
        await view.StartCommand.ExecuteAsync(null);
        await UntilAsync(() => view.Approvals.Count == 1, "the request for approval");

        var approval = view.Approvals[0];

        await Other.AnswerAsync(session.Id, approval.Run, approval.Id, approved: true, Token);

        // The user answers a request that the console client decided a moment ago. The answer changes nothing, and is no failure.
        await approval.DenyCommand.ExecuteAsync(null);

        view.Problem.Should().BeNull();
        view.Approvals.Should().BeEmpty();

        await UntilAsync(() => view.Outcome is not null, "the end of the run");

        view.Outcome!.Succeeded.Should().BeTrue();
        view.Events.Single(line => line.Kind == "Approval decided").Text.Should().Be("run-1-approval-1: Approved by console.");
    });

    [Fact]
    public Task View_Should_ShowTheRunThatAnotherClientStarted_AndStopIt() => Ui(async () =>
    {
        Models.Enqueue(new ScriptedModel(Answer));
        Models.Enqueue(new ScriptedModel(ScriptedModel.Forever));

        var session = await Other.OpenSessionAsync(new(Workspace), Token);

        await Other.StartRunAsync(session.Id, TaskRequest.Coding(task), Token);
        await EndOfRunAsync(session.Id);
        await Other.StartRunAsync(session.Id, TaskRequest.Coding("Greet Ada."), Token);

        await using var view = RunOf(ClientOf(Host));

        // What happened in the session before the application followed it is shown as well, and the last run is the one on the screen.
        await view.AttachAsync(await Other.GetSessionAsync(session.Id, Token));
        await UntilAsync(() => view.Activity == "Waiting for the model." && view.Events[0].Text.StartsWith("run-2", StringComparison.Ordinal), "the run of the other client");

        view.Events[0].Text.Should().Be("run-2 by console: Greet Ada.");
        view.IsRunning.Should().BeTrue();
        view.Outcome.Should().BeNull();
        view.StartCommand.CanExecute(null).Should().BeFalse();

        await view.StopCommand.ExecuteAsync(null);
        await UntilAsync(() => view.Outcome is not null, "the end of the run");

        view.Outcome!.Title.Should().StartWith("Cancelled after");
    });

    [Fact]
    public Task View_Should_LeaveTheSession_WhenAnotherClientClosesIt() => Ui(async () =>
    {
        var session = await Other.OpenSessionAsync(new(Workspace), Token);

        await using var view = RunOf(ClientOf(Host));

        await view.AttachAsync(session);
        view.TaskText = task;
        await Other.CloseSessionAsync(session.Id, Token);
        await UntilAsync(() => view.Workspace is null, "the end of the session");

        view.Activity.Should().Be("The session was closed in the agent service.");
        view.StartCommand.CanExecute(null).Should().BeFalse();
        view.Problem.Should().BeNull();
        Unreachable.Should().BeEmpty();
    });

    [Fact]
    public Task View_Should_SayThatTheConnectionIsLost_WhenTheEventsCannotBeFollowed() => Ui(async () =>
    {
        await using var view = RunOf(UnreachableClient());

        await view.AttachAsync(new("session-1", Workspace, null, 0, []));
        await UntilAsync(() => view.Workspace is null, "the loss of the connection");

        view.Activity.Should().Be("The connection to the agent service is lost.");
        view.Problem.Should().Be("The agent service cannot be reached.");
        Unreachable.Should().Equal("The agent service cannot be reached.");
    });

    [Fact]
    public Task Detach_Should_StopFollowingTheSession_AndKeepWhatTheLastRunDid() => Ui(async () =>
    {
        Models.Enqueue(new ScriptedModel(Answer));

        var session = await Other.OpenSessionAsync(new(Workspace), Token);
        var view = RunOf(ClientOf(Host));

        await view.AttachAsync(session);
        view.TaskText = task;
        await view.StartCommand.ExecuteAsync(null);
        await UntilAsync(() => view.Outcome is not null, "the end of the run");
        await view.DetachAsync();

        view.Workspace.Should().BeNull();
        view.Activity.Should().BeEmpty();
        view.Events.Should().NotBeEmpty();
        view.Outcome.Should().NotBeNull();
        view.StartCommand.CanExecute(null).Should().BeFalse();

        // A view that follows nothing is left without anything to do, and a view that follows again starts with an empty display.
        await view.DetachAsync();
        await view.AttachAsync(session with { Workspace = "elsewhere" });

        view.Workspace.Should().Be("elsewhere");
        view.Outcome.Should().BeNull();

        await view.DisposeAsync();

        view.Workspace.Should().BeNull();
    });

    [Fact]
    public Task Commands_Should_SayThatTheServiceCannotBeReached() => Ui(async () =>
    {
        await using var view = RunOf(UnreachableClient(patient: true));

        await view.AttachAsync(new("session-1", Workspace, null, 0, []));
        view.TaskText = task;
        await view.StartCommand.ExecuteAsync(null);

        view.Problem.Should().Be("The agent service cannot be reached.");
        view.IsRunning.Should().BeFalse();
        Unreachable.Should().Equal("The agent service cannot be reached.");

        view.Apply(started("run-1"));
        view.Apply(requested("run-1-approval-1", expires: null));
        await view.Approvals[0].ApproveCommand.ExecuteAsync(null);

        // An answer that did not arrive decided nothing, so the request still waits.
        view.Approvals.Should().ContainSingle();
        Unreachable.Should().HaveCount(2);

        await view.StopCommand.ExecuteAsync(null);

        view.StopCommand.CanExecute(null).Should().BeTrue();
        Unreachable.Should().HaveCount(3);
    });

    [Fact]
    public Task Commands_Should_CountARunAsWorkingOrAsStopping_WhileTheirRequestIsOnItsWay() => Ui(async () =>
    {
        GatedHandler handler = new();

        await using var view = RunOf(UnreachableClient(patient: true, handler));

        await view.AttachAsync(new("session-1", Workspace, null, 0, []));
        view.TaskText = task;

        var starting = view.StartCommand.ExecuteAsync(null);

        // The request is on its way. Until the service reports the run or refuses it, the run counts as working, and no second one is started.
        view.IsRunning.Should().BeTrue();
        view.StartCommand.CanExecute(null).Should().BeFalse();

        handler.Release();
        await starting;

        view.IsRunning.Should().BeFalse();
        view.StartCommand.CanExecute(null).Should().BeTrue();

        view.Apply(started("run-1"));

        var stopping = view.StopCommand.ExecuteAsync(null);

        // A run that was asked to stop is not asked a second time.
        view.StopCommand.CanExecute(null).Should().BeFalse();
        view.Activity.Should().Be("Stopping. The run ends at the next step of the agent.");

        handler.Release();
        await stopping;

        view.StopCommand.CanExecute(null).Should().BeTrue();
    });

    [Fact]
    public Task Approval_Should_ShowWhatTheServiceRefused_WhenItKnowsNoSuchRequest() => Ui(async () =>
    {
        var session = await Other.OpenSessionAsync(new(Workspace), Token);

        await using var view = RunOf(ClientOf(Host));

        await view.AttachAsync(session);
        view.Apply(requested("run-1-approval-1", expires: null));
        await view.Approvals[0].ApproveCommand.ExecuteAsync(null);

        view.Problem.Should().Be($"The session '{session.Id}' has no run 'run-1'.");
        view.Approvals.Should().ContainSingle();
        Unreachable.Should().BeEmpty();
    });

    [Fact]
    public void Apply_Should_ShowWhatTheAgentCounted_AndMarkWhatDidNotGoAsTheAgentWanted()
    {
        var view = RunOf(UnreachableClient());

        view.Apply(started("run-1"));

        view.IsRunning.Should().BeTrue();
        view.Activity.Should().Be("The agent started.");

        view.Apply(agent("runStarted", task, 0, new(0, 0, 0, 0)));
        view.Apply(agent("modelRequested", "2 messages", 1, new(0, 0, 0, 0)));
        view.Apply(agent("modelRetried", "The call failed with the status 503 and is tried again.", 1, new(0, 1, 0, 0)));
        view.Apply(agent("modelResponded", "Finish reason: Stop", 1, new(1, 1, 0, 0)));
        view.Apply(agent("toolStarted", "write_file (call-1)", 1, new(1, 1, 0, 0)));

        view.Activity.Should().Be("Running the tool write_file (call-1).");
        (view.ModelCalls, view.Retries, view.ToolCalls, view.Denials).Should().Be((1, 1, 0, 0));

        view.Apply(agent("permissionDenied", "write_file (call-1): The mode readOnly changes no file.", 1, new(1, 1, 0, 0)));
        view.Apply(agent("warning", "The answer names no tool.", 2, new(2, 1, 1, 1)));

        (view.ModelCalls, view.Retries, view.ToolCalls, view.Denials).Should().Be((2, 1, 1, 1));

        // An event of a part of the agent that nobody counts carries no counts, and changes none on the screen.
        view.Apply(agent("knowledgeContextProvided", "2 sections", 2));

        (view.ModelCalls, view.Retries, view.ToolCalls, view.Denials).Should().Be((2, 1, 1, 1));

        view.Apply(agent("modelRequested", "4 messages", 3, new(2, 1, 1, 1)));
        view.Apply(agent("usageReported", "4 model calls", 3, new(4, 1, 1, 1)));
        view.Apply(agent("runCompleted", "Succeeded: Done.", 3, new(4, 1, 1, 1)));

        // Two calls of a review came with the last events, which nothing else told.
        (view.ModelCalls, view.Retries, view.ToolCalls, view.Denials).Should().Be((4, 1, 1, 1));
        view.Iteration.Should().Be(3);
        view.Activity.Should().Be("Waiting for the model.");
        view.Events.Select(line => (line.Step, line.Kind, line.IsProblem)).Should().Equal(
            ("", "Run started", false),
            ("1", "Model requested", false),
            ("1", "Model retried", true),
            ("1", "Model responded", false),
            ("1", "Tool started", false),
            ("1", "Permission denied", true),
            ("2", "Warning", true),
            ("2", "Knowledge context provided", false),
            ("3", "Model requested", false));
        view.Events[2].Should().Be(new EventLine(Wording.TimeOf(moment), "1", "Model retried", "The call failed with the status 503 and is tried again.", true));
    }

    [Fact]
    public void Apply_Should_ShowTheRequestsForApproval_UntilTheyAreDecided_OrTheirRunEnded()
    {
        var view = RunOf(UnreachableClient());

        view.Apply(started("run-1"));
        view.Apply(requested("run-1-approval-1", moment.AddMinutes(10)));
        view.Apply(requested("run-1-approval-2", expires: null));
        view.Apply(requested("run-1-approval-3", expires: null));
        view.Apply(requested("run-1-approval-4", expires: null));

        view.Approvals.Select(approval => approval.Waits).Should().StartWith(
            [$"Without an answer it counts as denied at {Wording.TimeOf(moment.AddMinutes(10))}.", "It waits for an answer until the run stops."]);
        view.Activity.Should().Be("Waiting for your approval.");

        view.Apply(decided(ServiceEventTypes.ApprovalAnswered, "run-1-approval-1", approved: true, "console"));
        view.Apply(decided(ServiceEventTypes.ApprovalAnswered, "run-1-approval-2", approved: false, "console"));
        view.Apply(decided(ServiceEventTypes.ApprovalExpired, "run-1-approval-3", approved: null, client: null));

        // A request that is not on the screen any more is decided without a change of the list.
        view.Apply(decided(ServiceEventTypes.ApprovalAnswered, "run-1-approval-9", approved: true, "console"));

        view.Approvals.Select(approval => approval.Id).Should().Equal("run-1-approval-4");
        view.Events.Where(line => line.Kind == "Approval decided").Select(line => (line.Text, line.IsProblem)).Should().Equal(
            ("run-1-approval-1: Approved by console.", false),
            ("run-1-approval-2: Denied by console.", true),
            ("run-1-approval-3: Nobody answered in time, so the request counts as denied.", true),
            ("run-1-approval-9: Approved by console.", false));

        view.Apply(new() { Sequence = 9, Type = ServiceEventTypes.RunEnded, Time = moment, Run = "run-1", Result = new("failed", "The model gave no answer.", 2, null) });

        view.Approvals.Should().BeEmpty();
        view.IsRunning.Should().BeFalse();
        view.Outcome!.Title.Should().Be("Failed after 2 iterations");
        view.Events[^1].Should().Be(new EventLine(Wording.TimeOf(moment), "", "Run ended", "Failed after 2 iterations", true));
    }

    [Fact]
    public void Apply_Should_KeepTheDisplayWithinItsLimits()
    {
        RunViewModel view = new(UnreachableClient(), Unreachable.Add) { MaxLines = 3 };

        view.Apply(started("run-2", new("continuation", "", "general", "", "task-7")));
        view.Apply(agent("warning", "One line\nand another\r\nand a third", 1));
        view.Apply(agent("warning", new string('x', 501), 1));
        view.Apply(agent("warning", new string('y', 500), 1));

        // An event of a type that a later version of the protocol added is left out.
        view.Apply(new() { Sequence = 5, Type = "session.renamed", Time = moment, Run = "run-2" });

        view.Events.Select(line => line.Text).Should().Equal("One line and another and a third", new string('x', 500) + "...", new string('y', 500));

        view.Apply(started("run-3", new("continuation", "", "general", "", "task-7")));

        view.Events.Should().ContainSingle().Which.Text.Should().Be("run-3 by console: continuation of the task 'task-7'");
    }

    [Fact]
    public async Task View_Should_NeedAClient_AndASessionToFollow()
    {
        var withoutClient = () => new RunViewModel(null!, Unreachable.Add);
        var withoutSession = () => RunOf(UnreachableClient()).AttachAsync(null!);

        withoutClient.Should().Throw<ArgumentNullException>();
        await withoutSession.Should().ThrowAsync<ArgumentNullException>();
    }

    private static ServiceEvent started(string run, TaskInfo? work = null) =>
        new() { Sequence = 1, Type = ServiceEventTypes.RunStarted, Time = moment, Run = run, Client = "console", Task = work ?? new("coding", task, "general", "", "") };

    private static ServiceEvent agent(string kind, string message, int iteration, CountsInfo? counts = null) =>
        new() { Sequence = 2, Type = ServiceEventTypes.Agent, Time = moment, Run = "run-1", Kind = kind, Iteration = iteration, Message = message, Counts = counts };

    private static ServiceEvent requested(string id, DateTimeOffset? expires) =>
        new()
        {
            Sequence = 3,
            Type = ServiceEventTypes.ApprovalRequested,
            Time = moment,
            Run = "run-1",
            Approval = new(id, "run-1", "read_file", "Read README.md", moment, expires),
        };

    private static ServiceEvent decided(string type, string id, bool? approved, string? client) =>
        new() { Sequence = 4, Type = type, Time = moment, Run = "run-1", ApprovalId = id, Approved = approved, Client = client };
}
