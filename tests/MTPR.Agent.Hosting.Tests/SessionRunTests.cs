using System.Runtime.Versioning;
using System.Text.Json;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Hosting.Tests.TestDoubles;

namespace MTPR.Agent.Hosting.Tests;

public sealed class SessionRunTests : HostingTest
{
    private const string client = "tests";
    private const string answer = "The sample greets people.";

    private static readonly TimeSpan longestRun = TimeSpan.FromMinutes(2);

    [Fact]
    public async Task Run_Should_WorkOnACodingTask_AndReportWhatHappensAsEvents()
    {
        await using SessionHost host = new();
        var session = host.Open(new() { Workspace = Workspace, Settings = ReadOnlySettings() });
        var task = SessionTask.Coding("What does the sample do?");

        var run = session.Start(task, new ScriptedModel(answer), client);
        var result = await run.Completion.WaitAsync(longestRun, Token);

        result.Status.Should().Be(AgentStatus.Succeeded);
        result.Summary.Should().Be(answer);
        run.Id.Should().Be("run-1");
        run.SessionId.Should().Be("session-1");
        run.Work.Should().Be(task);
        run.Client.Should().Be(client);
        run.State.Should().Be(RunState.Ended);
        run.Result.Should().BeSameAs(result);
        run.Configuration.Agent.Model.Should().Be("scripted");
        run.PendingApprovals.Should().BeEmpty();
        session.ActiveRun.Should().BeNull();
        session.Runs.Should().Equal(run);
        session.FindRun("run-1").Should().BeSameAs(run);
        session.FindRun("run-9").Should().BeNull();

        // The events are numbered without a gap, from the start of the run to its end.
        var events = session.EventsAfter(0);

        events.Select(found => found.Sequence).Should().Equal(Enumerable.Range(1, events.Count).Select(number => (long)number));
        events[0].Should().Be(new RunStartedEvent(1, run.StartedAt, "run-1", task, client));
        events.OfType<AgentProgressEvent>().Select(progress => progress.Event.Kind)
            .Should().Contain([AgentEventKind.RunStarted, AgentEventKind.ModelRequested, AgentEventKind.RunCompleted]);
        events[^1].Should().BeOfType<RunEndedEvent>().Which.Result.Should().BeSameAs(result);
        session.LastSequence.Should().Be(events.Count);

        // The audit log of the run records which client started it.
        var started = AuditEntries().Single(entry => entry.GetProperty("kind").GetString() == "session.run.started");

        started.GetProperty("run").GetString().Should().Be("run-1");
        started.GetProperty("data").GetRawText().Should().Be("""{"session":"session-1","task":"Coding","identifier":"","client":"tests"}""");
    }

    [Fact]
    public async Task Run_Should_LeaveARequestForApprovalToTheClients()
    {
        await using SessionHost host = new();
        var session = host.Open(new() { Workspace = Workspace, Settings = ReadOnlySettings("""[{ "tool": "read_file", "decision": "ask" }]""") });
        ScriptedModel model = new(ScriptedModel.ToolCall("read_file", """{"path":"README.md"}"""), answer);

        var run = session.Start(SessionTask.Coding("Read the README."), model, client);
        var request = await firstRequestAsync(session);

        run.State.Should().Be(RunState.Running);
        run.Result.Should().BeNull();
        run.PendingApprovals.Should().Equal(request);
        request.Action.Should().Be("read_file");

        run.Answer(request.Id, approved: true, "console").Should().Be(ApprovalAnswerOutcome.Accepted);

        var result = await run.Completion.WaitAsync(longestRun, Token);

        result.Status.Should().Be(AgentStatus.Succeeded);
        model.Calls.Should().Be(2);

        // The answer comes before what the run does with it, and the audit log records who gave it.
        var events = session.EventsAfter(0);
        var answered = events.OfType<ApprovalAnsweredEvent>().Single();
        var read = events.OfType<AgentProgressEvent>().First(progress => progress.Event.Kind == AgentEventKind.ToolCompleted);

        answered.Approval.Should().Be(request.Id);
        answered.Approved.Should().BeTrue();
        answered.Client.Should().Be("console");
        answered.Sequence.Should().BeLessThan(read.Sequence);

        var entries = AuditEntries();

        entries.Single(entry => entry.GetProperty("kind").GetString() == "session.approval.answered").GetProperty("data").GetRawText()
            .Should().Be($$"""{"approval":"{{request.Id}}","action":"read_file","approved":true,"client":"console"}""");
        entries.Single(entry => entry.GetProperty("kind").GetString() == "approval.answered").GetProperty("data").GetProperty("decidedBy").GetString()
            .Should().Be("user");
    }

    [Fact]
    public async Task Run_Should_EndAsCancelled_WhenItIsStopped_AndLetTheNextRunStart()
    {
        await using SessionHost host = new();
        var session = host.Open(new() { Workspace = Workspace, Settings = ReadOnlySettings() });

        var run = session.Start(SessionTask.Coding("What does the sample do?"), new ScriptedModel(ScriptedModel.Forever), client);
        var second = () => session.Start(SessionTask.Coding("Greet Ada."), new ScriptedModel(answer), client);

        session.ActiveRun.Should().BeSameAs(run);
        second.Should().Throw<HostingException>().WithMessage("The session 'session-1' runs 'run-1'. A session runs one task at a time.")
            .Which.Problem.Should().Be(HostingProblem.Conflict);

        run.Stop();

        (await run.Completion.WaitAsync(longestRun, Token)).Status.Should().Be(AgentStatus.Cancelled);

        // Stopping a run that ended changes nothing, and the session runs the next task.
        run.Stop();

        var next = session.Start(SessionTask.Coding("What does the sample do?"), new ScriptedModel(answer), client);

        next.Id.Should().Be("run-2");
        (await next.Completion.WaitAsync(longestRun, Token)).Status.Should().Be(AgentStatus.Succeeded);
    }

    [Fact]
    public async Task Run_Should_LetTheNextOneStart_AsSoonAsItHasAResult()
    {
        const int runs = 25;

        await using SessionHost host = new();
        var session = host.Open(new() { Workspace = Workspace, Settings = ReadOnlySettings() });
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(Token);

        limit.CancelAfter(longestRun);

        for (var number = 0; number < runs; number++)
        {
            var run = session.Start(SessionTask.Coding("What does the sample do?"), new ScriptedModel(answer), client);

            // Whoever asks for the run instead of waiting for its end can see the result in the very moment in which it is there.
            while (run.Result is null)
            {
                limit.Token.ThrowIfCancellationRequested();
            }
        }

        session.Runs.Should().HaveCount(runs);
        (await session.Runs[^1].Completion.WaitAsync(longestRun, Token)).Status.Should().Be(AgentStatus.Succeeded);
    }

    [Fact]
    public async Task Close_Should_StopTheRunThatWorks_AndWaitForIt()
    {
        await using SessionHost host = new();
        var session = host.Open(new() { Workspace = Workspace, Settings = ReadOnlySettings() });
        var run = session.Start(SessionTask.Coding("What does the sample do?"), new ScriptedModel(ScriptedModel.Forever), client);
        var reading = session.ReadEventsAsync(0, Token).ToListAsync(Token).AsTask();

        (await host.CloseAsync(session.Id).WaitAsync(longestRun, Token)).Should().BeTrue();

        run.Result!.Status.Should().Be(AgentStatus.Cancelled);

        // A reader of the events gets the end of the run, and then its reading ends.
        var events = await reading.WaitAsync(longestRun, Token);

        events[^1].Should().BeOfType<RunEndedEvent>();
        events.Should().Equal(session.EventsAfter(0));
    }

    [Fact]
    public async Task Start_Should_RefuseSettingsThatCannotBeUsed()
    {
        await using SessionHost host = new();
        var session = host.Open(new() { Workspace = Workspace, Settings = SettingsOf("""{ "maxIterations": 0 }""") });

        var act = () => session.Start(SessionTask.Coding("Greet Ada."), new ScriptedModel(answer), client);

        var refused = act.Should().Throw<HostingException>().WithMessage("The configuration of the agent is not valid.*").Which;

        refused.InnerException.Should().BeOfType<ConfigurationException>();
        refused.Problem.Should().Be(HostingProblem.Invalid);
        session.Runs.Should().BeEmpty();
        session.ActiveRun.Should().BeNull();
        session.LastSequence.Should().Be(0);
    }

    [Fact]
    public async Task Start_Should_RefuseSettingsInsideTheWorkspace()
    {
        await using SessionHost host = new();
        var inside = Path.Combine(Workspace, "settings.json");

        File.WriteAllText(inside, """{ "model": "scripted" }""");

        var session = host.Open(new() { Workspace = Workspace, Settings = new SessionSettings([inside], new Dictionary<string, string>()) });
        var act = () => session.Start(SessionTask.Coding("Greet Ada."), new ScriptedModel(answer), client);

        act.Should().Throw<HostingException>()
            .WithMessage($"The configuration file '{inside}' lies inside the workspace. * what the agent may do.")
            .WithInnerException<ArgumentException>();
    }

    [Fact]
    public async Task Start_Should_RefuseAnAgentThatCannotBeAssembled()
    {
        await using SessionHost host = new();
        var settings = SettingsOf($$"""
            {
              "model": "scripted",
              "limits": { "maxCost": 1 },
              "audit": { "directory": {{JsonSerializer.Serialize(AuditDirectory)}} }
            }
            """);
        var session = host.Open(new() { Workspace = Workspace, Settings = settings });

        var act = () => session.Start(SessionTask.Coding("Greet Ada."), new ScriptedModel(answer), client);

        // The user gets the reason without the parameter of the method that gave it. Nothing began, so there is no log of it either.
        act.Should().Throw<HostingException>()
            .WithMessage("A cost limit needs the price of the model 'scripted', because a cost that is not known cannot be limited.")
            .WithInnerException<ArgumentException>();
        session.ActiveRun.Should().BeNull();
        Directory.EnumerateFiles(AuditDirectory).Should().BeEmpty();
    }

    [Fact]
    public async Task Start_Should_RefuseCheckpointsInsideTheWorkspace_AndLeaveNoAuditLog()
    {
        await using SessionHost host = new();
        var session = host.Open(new() { Workspace = Workspace, Settings = ReadOnlySettings(), CheckpointDirectory = Path.Combine(Workspace, "checkpoints") });

        var act = () => session.Start(SessionTask.Engineering("Explain the sample."), new ScriptedModel(answer), client);

        act.Should().Throw<HostingException>()
            .WithMessage("The checkpoint directory must lie outside the workspace, because every file inside the workspace is part of the changes of a task.");
        session.ActiveRun.Should().BeNull();
        Directory.EnumerateFiles(AuditDirectory).Should().BeEmpty();
    }

    [Fact]
    public async Task Start_Should_NameTheDirectory_WhenTheAuditLogCannotBeOpened_AndRunOnceItCan()
    {
        await using SessionHost host = new();
        var session = host.Open(new() { Workspace = Workspace, Settings = ReadOnlySettings() });

        // A file lies where the directory of the audit logs belongs.
        await File.WriteAllTextAsync(AuditDirectory, "Not a directory.", Token);

        var act = () => session.Start(SessionTask.Coding("What does the sample do?"), new ScriptedModel(answer), client);

        var refused = act.Should().Throw<HostingException>().WithMessage($"The audit log cannot be opened in '{AuditDirectory}'. *").Which;

        refused.InnerException.Should().BeAssignableTo<IOException>();
        refused.Problem.Should().Be(HostingProblem.Invalid);
        session.Runs.Should().BeEmpty();
        session.ActiveRun.Should().BeNull();
        session.LastSequence.Should().Be(0);

        File.Delete(AuditDirectory);

        var run = act();

        run.Id.Should().Be("run-1");
        (await run.Completion.WaitAsync(longestRun, Token)).Status.Should().Be(AgentStatus.Succeeded);
    }

    [Fact]
    [SupportedOSPlatform("windows")]
    public async Task Start_Should_SayWhy_WhenTheAuditLogDoesNotTakeItsFirstEntry_AndCloseTheLog()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Only Windows keeps a program from writing to a part of a file that another one locked.");

        FileStream? held = null;

        // The host reads the clock for the first entry, when the log is open already.
        await using SessionHost host = new(new() { TimeProvider = new ObservedTimeProvider(() => held ??= holdTheAuditLog()) });
        var session = host.Open(new() { Workspace = Workspace, Settings = ReadOnlySettings() });

        var act = () => session.Start(SessionTask.Coding("What does the sample do?"), new ScriptedModel(answer), client);

        act.Should().Throw<HostingException>().WithInnerException<IOException>().Which.Message.Should().Contain(held!.Name);
        session.Runs.Should().BeEmpty();
        session.ActiveRun.Should().BeNull();
        session.LastSequence.Should().Be(0);

        await held.DisposeAsync();

        // Windows deletes no file that somebody holds open, so the log of the run that did not start is closed.
        File.Delete(held.Name);

        (await act().Completion.WaitAsync(longestRun, Token)).Status.Should().Be(AgentStatus.Succeeded);
    }

    [Fact]
    public async Task Start_Should_RefuseAnEngineeringTask_WhenTheSessionKeepsNoCheckpoints()
    {
        await using SessionHost host = new();
        var session = host.Open(new() { Workspace = Workspace, Settings = ReadOnlySettings() });

        var engineering = () => session.Start(SessionTask.Engineering("Explain the sample."), new ScriptedModel(answer), client);
        var continuation = () => session.Start(SessionTask.Continue("explain"), new ScriptedModel(answer), client);

        engineering.Should().Throw<HostingException>().WithMessage("The session 'session-1' keeps no checkpoints, so it cannot run an engineering task.");
        continuation.Should().Throw<HostingException>().Which.Problem.Should().Be(HostingProblem.Invalid);
    }

    [Fact]
    public async Task Run_Should_WorkOnAnEngineeringTask_UntilItIsStopped()
    {
        await using SessionHost host = new();
        var session = host.Open(new() { Workspace = Workspace, Settings = ReadOnlySettings(), CheckpointDirectory = Checkpoints });

        var run = session.Start(SessionTask.Engineering("Explain the sample.", identifier: "explain"), new ScriptedModel(ScriptedModel.Forever), client);

        await waitForAsync(session, AgentEventKind.TaskStarted);
        run.Stop();

        (await run.Completion.WaitAsync(longestRun, Token)).Status.Should().Be(AgentStatus.Cancelled);
    }

    [Fact]
    public async Task Run_Should_EndAsFailed_WhenItContinuesATaskThatHasNoCheckpoint()
    {
        await using SessionHost host = new();
        var session = host.Open(new() { Workspace = Workspace, Settings = ReadOnlySettings(), CheckpointDirectory = Checkpoints });

        var run = session.Start(SessionTask.Continue("missing"), new ScriptedModel(), client);
        var result = await run.Completion.WaitAsync(longestRun, Token);

        result.Status.Should().Be(AgentStatus.Failed);
        result.Summary.Should().Contain("missing");
        session.ActiveRun.Should().BeNull();
    }

    [Fact]
    [SupportedOSPlatform("windows")]
    public async Task Run_Should_EndAsFailed_WhenItsAuditLogCannotBeWritten_AndLetTheNextRunStart()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Only Windows keeps a program from writing to a part of a file that another one locked.");

        SessionHost host = new();
        var session = host.Open(new() { Workspace = Workspace, Settings = ReadOnlySettings() });
        FileStream? held = null;
        Func<CancellationToken, Task<LanguageModelResponse>> holdTheLogAndAnswer = _ =>
        {
            held = holdTheAuditLog();

            return Task.FromResult(new LanguageModelResponse(answer, FinishReason.Stop, new TokenUsage(10, 5)));
        };

        var run = session.Start(SessionTask.Coding("What does the sample do?"), new ScriptedModel(holdTheLogAndAnswer), client);
        var result = await run.Completion.WaitAsync(longestRun, Token);

        // The run says which file it could not write, and it ended for whoever waits for it.
        result.Status.Should().Be(AgentStatus.Failed);
        result.Summary.Should().Contain(held!.Name);
        session.EventsAfter(0)[^1].Should().BeOfType<RunEndedEvent>().Which.Result.Should().BeSameAs(result);
        session.ActiveRun.Should().BeNull();

        await held.DisposeAsync();

        // Nothing of the failure stays in the session: the next run has an audit log of its own.
        var next = session.Start(SessionTask.Coding("What does the sample do?"), new ScriptedModel(answer), client);

        (await next.Completion.WaitAsync(longestRun, Token)).Status.Should().Be(AgentStatus.Succeeded);
        (await host.CloseAsync(session.Id).WaitAsync(longestRun, Token)).Should().BeTrue();
    }

    [Fact]
    public async Task Run_Should_UseTheKnowledgeOfTheWorkspace()
    {
        await using SessionHost host = new();
        var memory = Path.Combine(Root, "memory.json");
        var session = host.Open(new() { Workspace = Workspace, Settings = ReadOnlySettings(), Knowledge = new KnowledgeOptions(memoryFile: memory) });

        var run = session.Start(SessionTask.Coding("What does the sample do?"), new ScriptedModel(answer), client);

        (await run.Completion.WaitAsync(longestRun, Token)).Status.Should().Be(AgentStatus.Succeeded);
        session.EventsAfter(0).OfType<AgentProgressEvent>().Should().Contain(progress => progress.Event.Kind == AgentEventKind.MemoryStored);
        File.Exists(memory).Should().BeTrue();
    }

    [Fact]
    public async Task Run_Should_KeepNoAuditLog_WhenTheSettingsNameNone()
    {
        await using SessionHost host = new();
        var settings = SettingsOf("""{ "model": "scripted", "permissions": { "mode": "readOnly", "rules": [] } }""");
        var session = host.Open(new() { Workspace = Workspace, Settings = settings });

        var run = session.Start(SessionTask.Coding("What does the sample do?"), new ScriptedModel(answer), client);

        (await run.Completion.WaitAsync(longestRun, Token)).Status.Should().Be(AgentStatus.Succeeded);
        Directory.Exists(AuditDirectory).Should().BeFalse();
    }

    [Fact]
    public async Task Run_Should_RunAWorkflow_WithoutAModel_InASessionThatKeepsNoCheckpoints()
    {
        await using SessionHost host = new();
        var session = host.Open(new() { Workspace = Workspace, Settings = ReadOnlySettings() });
        var task = SessionTask.Workflow("dotnet.verify-module", "Billing");

        // The workspace has no test project of the module, so the workflow ends before it runs a command.
        var run = session.Start(task, model: null, client);
        var result = await run.Completion.WaitAsync(longestRun, Token);

        result.Status.Should().Be(AgentStatus.Failed);
        result.Summary.Should().StartWith("No test project belongs to the module 'Billing'");
        result.Report!.ModelCalls.Should().Be(0);
        run.Work.Should().Be(task);
        session.EventsAfter(0).OfType<AgentProgressEvent>().Select(progress => progress.Event.Kind).Should().Equal(
            AgentEventKind.RunStarted, AgentEventKind.UsageReported, AgentEventKind.RunCompleted);

        // The audit log records the run as a workflow, by its name, and no model call.
        var entries = AuditEntries();
        var started = entries.Single(entry => entry.GetProperty("kind").GetString() == "session.run.started");

        started.GetProperty("data").GetRawText().Should().Be("""{"session":"session-1","task":"Workflow","identifier":"dotnet.verify-module","client":"tests"}""");
        entries.Should().NotContain(entry => entry.GetProperty("kind").GetString() == "model.called");
    }

    [Fact]
    public async Task Start_Should_RefuseATaskOfTheAgent_WithoutAModel()
    {
        await using SessionHost host = new();
        var session = host.Open(new() { Workspace = Workspace, Settings = ReadOnlySettings(), CheckpointDirectory = Checkpoints });

        var coding = () => session.Start(SessionTask.Coding("Greet Ada."), null, client);
        var engineering = () => session.Start(SessionTask.Engineering("Greet Ada."), null, client);

        coding.Should().Throw<ArgumentNullException>().WithParameterName("model");
        engineering.Should().Throw<ArgumentNullException>().WithParameterName("model");
        session.ActiveRun.Should().BeNull();
    }

    [Fact]
    public async Task Start_And_Answer_Should_CheckTheirArguments()
    {
        await using SessionHost host = new();
        var session = host.Open(new() { Workspace = Workspace, Settings = ReadOnlySettings() });

        var withoutTask = () => session.Start(null!, new ScriptedModel(), client);
        var withoutModel = () => session.Start(SessionTask.Coding("Greet Ada."), null!, client);
        var withoutClient = () => session.Start(SessionTask.Coding("Greet Ada."), new ScriptedModel(), " ");

        withoutTask.Should().Throw<ArgumentNullException>();
        withoutModel.Should().Throw<ArgumentNullException>();
        withoutClient.Should().Throw<ArgumentException>();

        var run = session.Start(SessionTask.Coding("What does the sample do?"), new ScriptedModel(answer), client);

        await run.Completion.WaitAsync(longestRun, Token);

        var withoutApproval = () => run.Answer(" ", approved: true, client);
        var withoutAnswerer = () => run.Answer("run-1-approval-1", approved: true, "");

        withoutApproval.Should().Throw<ArgumentException>();
        withoutAnswerer.Should().Throw<ArgumentException>();
        run.Answer("run-1-approval-1", approved: true, client).Should().Be(ApprovalAnswerOutcome.NotFound);
    }

    /// <summary>
    /// Does what another program, such as a backup, may do to the audit log of a run: it reads the file, and holds its end, where the next entry goes.
    /// </summary>
    [SupportedOSPlatform("windows")]
    private FileStream holdTheAuditLog()
    {
        FileStream held = new(Directory.EnumerateFiles(AuditDirectory).Single(), FileMode.Open, FileAccess.Read, FileShare.ReadWrite);

        held.Lock(held.Length, 1 << 20);

        return held;
    }

    private static async Task<ApprovalRequest> firstRequestAsync(Session session)
    {
        await foreach (var found in session.ReadEventsAsync(0, Token))
        {
            if (found is ApprovalRequestedEvent asked)
            {
                return asked.Request;
            }
        }

        throw new InvalidOperationException("The events of a session do not end.");
    }

    private static async Task waitForAsync(Session session, AgentEventKind kind)
    {
        await foreach (var found in session.ReadEventsAsync(0, Token))
        {
            if (found is AgentProgressEvent progress && progress.Event.Kind == kind)
            {
                return;
            }
        }
    }
}
