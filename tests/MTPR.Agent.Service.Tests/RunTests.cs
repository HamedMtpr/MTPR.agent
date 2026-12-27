using System.Net;
using System.Net.Http.Json;
using MTPR.Agent.Client;
using MTPR.Agent.Service.Tests.TestDoubles;

namespace MTPR.Agent.Service.Tests;

public sealed class RunTests : ServiceTest
{
    [Fact]
    public async Task Run_Should_WorkOnACodingTask_AndSendWhatHappensAsEvents()
    {
        Models.Enqueue(new ScriptedModel(Answer));

        var session = await OpenAsync();
        var started = await Client.StartRunAsync(session.Id, TaskRequest.Coding("What does the sample do?"), Token);

        started.Id.Should().Be("run-1");
        started.Session.Should().Be(session.Id);
        started.Task.Should().Be(new TaskInfo("coding", "What does the sample do?", "general", "", ""));
        started.Client.Should().Be("tests");

        var events = await EventsUntilEndAsync(session.Id);

        // The events are numbered without a gap, from the start of the run to its end.
        events.Select(happened => happened.Sequence).Should().Equal(Enumerable.Range(1, events.Count).Select(number => (long)number));
        events[0].Should().BeEquivalentTo(new { Type = ServiceEventTypes.RunStarted, Run = "run-1", Task = started.Task, Client = "tests" });
        events[0].Time.Should().Be(started.StartedAt);
        events.Where(happened => happened.Type == ServiceEventTypes.Agent).Select(happened => happened.Kind)
            .Should().Contain(["runStarted", "modelRequested", "runCompleted"]);
        events.Where(happened => happened.Type == ServiceEventTypes.Agent).Should().OnlyContain(happened => happened.Run == "run-1" && happened.Message != null);

        var ended = events[^1];

        ended.Type.Should().Be(ServiceEventTypes.RunEnded);
        ended.Result!.Status.Should().Be("succeeded");
        ended.Result.Summary.Should().Be(Answer);
        ended.Result.Iterations.Should().BePositive();
        ended.Result.Usage.Should().BeEquivalentTo(
            new { ModelCalls = 1, ModelRetries = 0, PromptTokens = 10L, CompletionTokens = 5L, TokensEstimated = false, Cost = (decimal?)null, ToolCalls = 0, Commands = 0 });
        ended.Result.Usage!.DurationSeconds.Should().BeGreaterThanOrEqualTo(ended.Result.Usage.ModelSeconds);

        var run = await Client.GetRunAsync(session.Id, "run-1", Token);

        run.State.Should().Be("ended");
        run.Result.Should().Be(ended.Result);
        run.PendingApprovals.Should().BeEmpty();

        var current = await Client.GetSessionAsync(session.Id, Token);

        current.ActiveRun.Should().BeNull();
        current.LastSequence.Should().Be(ended.Sequence);
        current.Runs.Should().ContainSingle().Which.Should().BeEquivalentTo(run);

        // The audit log of the run records which client started it.
        AuditEntries().Single(entry => entry.GetProperty("kind").GetString() == "session.run.started")
            .GetProperty("data").GetProperty("client").GetString().Should().Be("tests");
    }

    [Fact]
    public async Task Events_Should_CarryWhatTheAgentCounted_UpToWhatTheUsageOfTheRunSays()
    {
        // The agent reads a file, tries to write one, which this mode denies, and answers.
        Models.Enqueue(new ScriptedModel(
            ScriptedModel.ToolCall("read_file", """{"path":"README.md"}"""),
            ScriptedModel.ToolCall("write_file", """{"path":"NOTES.md","content":"A note."}"""),
            Answer));

        var session = await OpenAsync();

        await Client.StartRunAsync(session.Id, TaskRequest.Coding("What does the sample do?"), Token);

        var events = await EventsUntilEndAsync(session.Id);
        var counts = events.Where(happened => happened.Type == ServiceEventTypes.Agent).Select(happened => happened.Counts).ToList();

        counts[0].Should().Be(new CountsInfo(ModelCalls: 0, ModelRetries: 0, ToolCalls: 0, DeniedCalls: 0));
        counts.Should().Contain(new CountsInfo(ModelCalls: 1, ModelRetries: 0, ToolCalls: 1, DeniedCalls: 0));
        counts[^1].Should().Be(new CountsInfo(ModelCalls: 3, ModelRetries: 0, ToolCalls: 2, DeniedCalls: 1));
        events[^1].Result!.Usage.Should().BeEquivalentTo(new { ModelCalls = 3, ModelRetries = 0, ToolCalls = 2 });

        // The service reports the start and the end of a run itself. Those events belong to the session and carry no counts.
        events.Where(happened => happened.Type != ServiceEventTypes.Agent).Should().OnlyContain(happened => happened.Counts == null);
    }

    [Fact]
    public async Task Start_Should_AnswerWithTheAddressOfTheRun_AndNameAClientThatNamesItselfNot()
    {
        Models.Enqueue(new ScriptedModel(Answer));

        var session = await OpenAsync();

        using var http = RawClient();
        using var response = await http.PostAsJsonAsync($"v1/sessions/{session.Id}/runs", TaskRequest.Coding("What does the sample do?"), ServiceProtocol.Json, Token);
        var run = await response.Content.ReadFromJsonAsync<RunInfo>(ServiceProtocol.Json, Token);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        response.Headers.Location!.OriginalString.Should().Be($"/v1/sessions/{session.Id}/runs/run-1");
        run!.Client.Should().Be("client");
        (await EventsUntilEndAsync(session.Id))[^1].Result!.Status.Should().Be("succeeded");
    }

    [Fact]
    public async Task Run_Should_EndAsCancelled_WhenAClientStopsIt_AndLetTheNextRunStart()
    {
        Models.Enqueue(new ScriptedModel(ScriptedModel.Forever));

        var session = await OpenAsync();
        var run = await Client.StartRunAsync(session.Id, TaskRequest.Coding("What does the sample do?"), Token);

        run.State.Should().Be("running");
        run.Result.Should().BeNull();

        // A session runs one task at a time.
        Models.Enqueue(new ScriptedModel());

        var busy = () => Client.StartRunAsync(session.Id, TaskRequest.Coding("Greet Ada."), Token);

        (await busy.Should().ThrowAsync<AgentServiceException>()).WithMessage("The session 'session-1' runs 'run-1'. *")
            .Which.Status.Should().Be(HttpStatusCode.Conflict);
        (await Client.GetSessionAsync(session.Id, Token)).ActiveRun.Should().Be("run-1");

        (await Client.StopRunAsync(session.Id, run.Id, Token)).Id.Should().Be("run-1");

        var events = await EventsUntilEndAsync(session.Id);

        events[^1].Result!.Status.Should().Be("cancelled");

        Models.Enqueue(new ScriptedModel(Answer));

        var next = await Client.StartRunAsync(session.Id, TaskRequest.Coding("What does the sample do?"), Token);

        next.Id.Should().Be("run-2");
        (await EventsUntilEndAsync(session.Id, events[^1].Sequence))[^1].Result!.Status.Should().Be("succeeded");
    }

    [Fact]
    public async Task Run_Should_WorkOnAnEngineeringTask_AndOnTheContinuationOfOne()
    {
        Models.Enqueue(new ScriptedModel(ScriptedModel.Forever));

        var session = await OpenAsync(Path.Combine(Root, "checkpoints"));
        var run = await Client.StartRunAsync(session.Id, TaskRequest.Engineering("Explain the sample.", "BUGFIX", "Sample.csproj", "explain"), Token);

        run.Task.Should().Be(new TaskInfo("engineering", "Explain the sample.", "bugFix", "Sample.csproj", "explain"));

        await FirstAsync(session.Id, happened => happened.Kind == "taskStarted");
        await Client.StopRunAsync(session.Id, run.Id, Token);

        var events = await EventsUntilEndAsync(session.Id);

        events[^1].Result!.Status.Should().Be("cancelled");

        // A continuation of a task that has no checkpoint fails before the agent reports anything that it used.
        Models.Enqueue(new ScriptedModel());

        var continued = await Client.StartRunAsync(session.Id, TaskRequest.Continuation("missing"), Token);

        continued.Task.Should().Be(new TaskInfo("continuation", "", "general", "", "missing"));

        var ended = (await EventsUntilEndAsync(session.Id, events[^1].Sequence))[^1];

        ended.Result!.Status.Should().Be("failed");
        ended.Result.Usage.Should().BeNull();
    }

    [Fact]
    public async Task Run_Should_TakeAnEngineeringTaskOfTheGeneralKind_WhenNoKindIsNamed()
    {
        Models.Enqueue(new ScriptedModel(ScriptedModel.Forever));

        var session = await OpenAsync(Path.Combine(Root, "checkpoints"));
        var run = await Client.StartRunAsync(session.Id, TaskRequest.Engineering("Explain the sample."), Token);

        run.Task.EngineeringKind.Should().Be("general");
        run.Task.Target.Should().BeEmpty();
        run.Task.Identifier.Should().NotBeEmpty();

        await Client.StopRunAsync(session.Id, run.Id, Token);
        (await EventsUntilEndAsync(session.Id))[^1].Type.Should().Be(ServiceEventTypes.RunEnded);
    }

    [Theory]
    [InlineData("poetry", "Write a poem.", null, null, "The kind of a task is message, coding, engineering or continuation.")]
    [InlineData("message", " ", null, null, "*")]
    [InlineData("coding", " ", null, null, "*")]
    [InlineData("engineering", "Explain the sample.", "poetry", null, "The kind of an engineering task 'poetry' is not known.")]
    [InlineData("engineering", "Explain the sample.", null, "../outside", "*")]
    [InlineData("continuation", "", null, null, "*")]
    public async Task Start_Should_RefuseATaskThatTheAgentCannotTake(string kind, string text, string? engineeringKind, string? identifier, string message)
    {
        Models.Enqueue(new ScriptedModel(Answer));

        var session = await OpenAsync(Path.Combine(Root, "checkpoints"));
        var act = () => Client.StartRunAsync(session.Id, new TaskRequest(kind, text, engineeringKind, Identifier: identifier), Token);

        (await act.Should().ThrowAsync<AgentServiceException>()).WithMessage(message).Which.Status.Should().Be(HttpStatusCode.BadRequest);
        (await Client.GetSessionAsync(session.Id, Token)).Runs.Should().BeEmpty();
    }

    [Fact]
    public async Task Start_Should_RefuseAnEngineeringTask_InASessionWithoutCheckpoints()
    {
        Models.Enqueue(new ScriptedModel(Answer));

        var session = await OpenAsync();
        var act = () => Client.StartRunAsync(session.Id, TaskRequest.Engineering("Explain the sample."), Token);

        (await act.Should().ThrowAsync<AgentServiceException>()).WithMessage("The session 'session-1' keeps no checkpoints, so it cannot run an engineering task.")
            .Which.Status.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Start_Should_NameTheDirectory_WhenTheAuditLogCannotBeOpened_AndRunOnceItCan()
    {
        var audit = Path.Combine(DataDirectory, "audit");

        // A file lies where the directory of the audit logs belongs.
        await File.WriteAllTextAsync(audit, "Not a directory.", Token);
        Models.Enqueue(new ScriptedModel(Answer));

        var session = await OpenAsync();
        var act = () => Client.StartRunAsync(session.Id, TaskRequest.Message("What does the sample do?"), Token);

        (await act.Should().ThrowAsync<AgentServiceException>()).WithMessage($"The audit log cannot be opened in '{audit}'. *")
            .Which.Status.Should().Be(HttpStatusCode.BadRequest);
        (await Client.GetSessionAsync(session.Id, Token)).Runs.Should().BeEmpty();

        File.Delete(audit);
        Models.Enqueue(new ScriptedModel(Answer));

        (await act()).Id.Should().Be("run-1");
        (await EventsUntilEndAsync(session.Id))[^1].Result!.Status.Should().Be("succeeded");
    }

    [Fact]
    public async Task Runs_Should_BeFoundOnlyInTheirSession()
    {
        var session = await OpenAsync();

        var run = () => Client.GetRunAsync(session.Id, "run-9", Token);
        var stop = () => Client.StopRunAsync("session-9", "run-1", Token);
        var start = () => Client.StartRunAsync("session-9", TaskRequest.Coding("Greet Ada."), Token);

        (await run.Should().ThrowAsync<AgentServiceException>()).WithMessage("The session 'session-1' has no run 'run-9'.")
            .Which.Status.Should().Be(HttpStatusCode.NotFound);
        (await stop.Should().ThrowAsync<AgentServiceException>()).WithMessage("The agent service has no open session 'session-9'.");
        (await start.Should().ThrowAsync<AgentServiceException>()).Which.Status.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Client_Should_NeedATaskAndARun()
    {
        var start = () => Client.StartRunAsync("session-1", null!, Token);
        var get = () => Client.GetRunAsync("session-1", " ", Token);

        await start.Should().ThrowAsync<ArgumentNullException>();
        await get.Should().ThrowAsync<ArgumentException>();
    }
}
