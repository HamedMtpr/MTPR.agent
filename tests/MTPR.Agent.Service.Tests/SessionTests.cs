using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using MTPR.Agent.Client;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Hosting;
using MTPR.Agent.Service.Protocol;
using MTPR.Agent.Service.Tests.TestDoubles;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Service.Tests;

public sealed class SessionTests : ServiceTest
{
    [Fact]
    public async Task Session_Should_OpenOnAWorkspace_AndStayUntilItIsClosed()
    {
        using var http = RawClient();
        using var response = await http.PostAsJsonAsync("v1/sessions", new OpenSessionRequest(Workspace), ServiceProtocol.Json, Token);
        var opened = await response.Content.ReadFromJsonAsync<SessionInfo>(ServiceProtocol.Json, Token);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        response.Headers.Location!.OriginalString.Should().Be("/v1/sessions/session-1");
        opened.Should().BeEquivalentTo(new SessionInfo("session-1", Path.GetFullPath(Workspace), null, 0, []));
        (await Client.GetSessionsAsync(Token)).Should().ContainSingle().Which.Id.Should().Be("session-1");
        (await Client.GetSessionAsync("session-1", Token)).Workspace.Should().Be(Path.GetFullPath(Workspace));
        (await Client.GetServiceAsync(Token)).Sessions.Should().Be(1);

        await Client.CloseSessionAsync("session-1", Token);

        (await Client.GetSessionsAsync(Token)).Should().BeEmpty();

        var get = () => Client.GetSessionAsync("session-1", Token);
        var close = () => Client.CloseSessionAsync("session-1", Token);

        (await get.Should().ThrowAsync<AgentServiceException>()).Which.Status.Should().Be(HttpStatusCode.NotFound);
        (await close.Should().ThrowAsync<AgentServiceException>()).WithMessage("The agent service has no open session 'session-1'.");
    }

    [Fact]
    public async Task Open_Should_RefuseASecondSessionOnAWorkspace_AndAWorkspaceThatDoesNotExist()
    {
        await OpenAsync();

        var again = () => OpenAsync();
        var missing = () => Client.OpenSessionAsync(new(Path.Combine(Root, "missing")), Token);

        (await again.Should().ThrowAsync<AgentServiceException>()).Which.Status.Should().Be(HttpStatusCode.Conflict);
        (await missing.Should().ThrowAsync<AgentServiceException>()).Which.Status.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Session_Should_NeverContradictItself_WhenRunsStartAndEndWhileItIsDescribed()
    {
        await using SessionHost host = new();
        var session = host.Open(new() { Workspace = Workspace, Settings = new SessionSettings([SettingsFile], new Dictionary<string, string>()) });
        var working = Task.Run(
            async () =>
            {
                for (var number = 0; number < 25; number++)
                {
                    await session.Start(SessionTask.Coding("What does the sample do?"), new ScriptedModel(Answer), "tests").Completion;
                }
            },
            Token);
        List<SessionInfo> wrong = [];

        while (!working.IsCompleted)
        {
            var description = ProtocolMapper.SessionOf(session);
            var last = session.EventsAfter(description.LastSequence - 1).FirstOrDefault(happened => happened.Sequence == description.LastSequence);

            if (!agrees(description, last))
            {
                wrong.Add(description);
            }
        }

        await working;
        wrong.Should().BeEmpty();

        // The run that works is the one without a result, and the runs know what the events up to the last one told.
        static bool agrees(SessionInfo description, SessionEvent? last) =>
            description.ActiveRun == description.Runs.SingleOrDefault(run => run.Result is null)?.Id
            && description.Runs.All(run => run.State == (run.Result is null ? "running" : "ended"))
            && last switch
            {
                RunStartedEvent started => description.Runs.Any(run => run.Id == started.Run),
                RunEndedEvent ended => description.Runs.Any(run => run.Id == ended.Run && run.Result is not null),
                _ => true,
            };
    }

    [Theory]
    [InlineData("gone")]
    [InlineData("gone/project")]
    public async Task Open_Should_RefuseALink_WhoseDirectoryIsGone(string name)
    {
        var target = Path.GetFullPath(Path.Combine(Root, name));
        var link = Path.Combine(Root, "link");
        await DirectoryLink.CreateAsync(link, target, Token);

        try
        {
            foreach (var act in (Func<Task>[])[() => Client.OpenSessionAsync(new(link), Token), () => Client.JoinSessionAsync(new(link), Token)])
            {
                (await act.Should().ThrowAsync<AgentServiceException>())
                    .WithMessage($"The workspace '{link}' is a link to '{target}', where no directory exists.")
                    .Which.Status.Should().Be(HttpStatusCode.BadRequest);
            }

            // Nobody works there, which is no mistake of whoever asks.
            (await Client.FindSessionAsync(link, Token)).Should().BeNull();
        }
        finally
        {
            DirectoryLink.Delete(link);
        }
    }

    [Fact]
    public async Task Join_Should_OpenASession_AndAnswerWithItFromThenOn()
    {
        using var http = RawClient();
        OpenSessionRequest request = new(Workspace) { Join = true };

        using var opened = await http.PostAsJsonAsync("v1/sessions", request, ServiceProtocol.Json, Token);
        using var joined = await http.PostAsJsonAsync("v1/sessions", request, ServiceProtocol.Json, Token);

        opened.StatusCode.Should().Be(HttpStatusCode.Created);
        opened.Headers.Location!.OriginalString.Should().Be("/v1/sessions/session-1");
        joined.StatusCode.Should().Be(HttpStatusCode.OK);
        joined.Headers.Location.Should().BeNull();
        (await joined.Content.ReadFromJsonAsync<SessionInfo>(ServiceProtocol.Json, Token)).Should().BeEquivalentTo(new SessionInfo("session-1", Workspace, null, 0, []));

        var missing = () => Client.JoinSessionAsync(new(Path.Combine(Root, "missing")), Token);

        (await missing.Should().ThrowAsync<AgentServiceException>()).Which.Status.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Join_Should_LeaveASessionWithWhatItWasOpenedWith()
    {
        Models.Enqueue(new ScriptedModel());
        await OpenAsync();

        var (session, opened) = await Client.JoinSessionAsync(new(Workspace, Checkpoints: Path.Combine(Root, "checkpoints")), Token);
        var start = () => Client.StartRunAsync(session.Id, TaskRequest.Engineering("Explain the sample."), Token);

        opened.Should().BeFalse();
        await start.Should().ThrowAsync<AgentServiceException>().WithMessage("The session 'session-1' keeps no checkpoints, so it cannot run an engineering task.");
    }

    [Fact]
    public async Task Service_Should_FindTheSessionOfAWorkspace_WhateverPathLeadsToIt()
    {
        // The characters of the name have a meaning in an address.
        var workspace = Directory.CreateDirectory(Path.Combine(Root, "a b+c&d#e%41 é")).FullName;
        var link = Path.Combine(Root, "link");
        await DirectoryLink.CreateAsync(link, workspace, Token);

        (await Client.FindSessionAsync(workspace, Token)).Should().BeNull();

        var session = await Client.OpenSessionAsync(new(workspace), Token);

        foreach (var path in (string[])[workspace, workspace + Path.DirectorySeparatorChar, Path.Combine(workspace, ".."), Path.Combine(workspace, "..", "link"), link])
        {
            var expected = path.EndsWith("..", StringComparison.Ordinal) ? null : session;

            (await Client.FindSessionAsync(path, Token)).Should().BeEquivalentTo(expected, path);
        }

        (await Client.JoinSessionAsync(new(link), Token)).Should().BeEquivalentTo((session, false));

        var again = () => Client.OpenSessionAsync(new(link), Token);

        (await again.Should().ThrowAsync<AgentServiceException>()).Which.Status.Should().Be(HttpStatusCode.Conflict);

        await Client.CloseSessionAsync(session.Id, Token);

        (await Client.FindSessionAsync(workspace, Token)).Should().BeNull();
    }

    [Fact]
    public async Task Workspaces_Should_HaveAConversationAndSettingsOfTheirOwn_WhenTheirPathsDifferOnlyInTheirCase()
    {
        var (upper, lower) = await TestDirectory.CreateTwinsAsync(Path.Combine(Root, "twins"), Token);
        JsonObject settings = new() { ["permissions"] = new JsonObject { ["mode"] = "automatic" }, ["limits"] = new JsonObject { ["maxToolCalls"] = 7 } };
        Models.Enqueue(new ScriptedModel(Answer));

        var (first, _) = await Client.JoinSessionAsync(new(upper), Token);
        await Client.UpdateSessionSettingsAsync(first.Id, settings, Token);
        await Client.StartRunAsync(first.Id, TaskRequest.Message("What does the sample do?"), Token);
        await EventsUntilEndAsync(first.Id);

        var (second, opened) = await Client.JoinSessionAsync(new(lower), Token);

        opened.Should().BeTrue();
        second.Should().BeEquivalentTo(new SessionInfo("session-2", lower, null, 0, []));
        (await Client.GetSessionSettingsAsync(second.Id, Token)).Changes.Should().BeEmpty();
        (await Client.FindSessionAsync(upper, Token))!.Runs.Should().ContainSingle();
        (await Client.FindSessionAsync(lower, Token))!.Id.Should().Be("session-2");
    }

    [Fact]
    public async Task Open_Should_TakeOnlyFullPaths()
    {
        // The service and its client can have different current directories, so a relative path could name another directory than the user meant.
        var workspace = () => Client.OpenSessionAsync(new("workspace"), Token);
        var documentation = () => Client.OpenSessionAsync(new(Workspace, new KnowledgeRequest(["docs"])), Token);
        var memory = () => Client.OpenSessionAsync(new(Workspace, new KnowledgeRequest([], "memory.json")), Token);
        var checkpoints = () => Client.OpenSessionAsync(new(Workspace, Checkpoints: "checkpoints"), Token);
        var session = () => Client.FindSessionAsync("workspace", Token);

        foreach (var act in (Func<Task>[])[workspace, session])
        {
            (await act.Should().ThrowAsync<AgentServiceException>())
                .WithMessage("The workspace 'workspace' is not given as a full path on the machine of the service.")
                .Which.Status.Should().Be(HttpStatusCode.BadRequest);
        }

        (await documentation.Should().ThrowAsync<AgentServiceException>()).WithMessage("The directory of the documentation 'docs' *");
        (await memory.Should().ThrowAsync<AgentServiceException>()).WithMessage("The memory file 'memory.json' *");
        (await checkpoints.Should().ThrowAsync<AgentServiceException>()).WithMessage("The checkpoint directory 'checkpoints' *");
        (await Client.GetSessionsAsync(Token)).Should().BeEmpty();
    }

    [Fact]
    public async Task Open_Should_RefuseAPathThatNoFileCanHave()
    {
        var path = Path.Combine(Root, "a\0b");
        (string What, Func<Task> Act)[] cases =
        [
            ("workspace", () => Client.OpenSessionAsync(new(path), Token)),
            ("workspace", () => Client.JoinSessionAsync(new(path), Token)),
            ("workspace", () => Client.FindSessionAsync(path, Token)),
            ("directory of the documentation", () => Client.OpenSessionAsync(new(Workspace, new KnowledgeRequest([path])), Token)),
            ("directory of the documentation", () => Client.OpenSessionAsync(new(Workspace, new KnowledgeRequest([null!])), Token)),
            ("memory file", () => Client.OpenSessionAsync(new(Workspace, new KnowledgeRequest([], path)), Token)),
            ("checkpoint directory", () => Client.OpenSessionAsync(new(Workspace, Checkpoints: path), Token)),
        ];

        foreach (var (what, act) in cases)
        {
            (await act.Should().ThrowAsync<AgentServiceException>())
                .WithMessage($"No file and no directory can have the path that is given for the {what}.")
                .Which.Status.Should().Be(HttpStatusCode.BadRequest);
        }

        // Windows refuses a path of this length, and on the other systems no directory has such a name.
        var tooLong = () => Client.OpenSessionAsync(new(Path.Combine(Root, new string('a', 40_000))), Token);

        (await tooLong.Should().ThrowAsync<AgentServiceException>()).Which.Status.Should().Be(HttpStatusCode.BadRequest);
        (await Client.GetSessionsAsync(Token)).Should().BeEmpty();
    }

    [Fact]
    public async Task Open_Should_GiveTheRunsTheKnowledgeOfTheWorkspace()
    {
        var documentation = Directory.CreateDirectory(Path.Combine(Root, "docs")).FullName;
        var memory = Path.Combine(Root, "memory.json");

        await File.WriteAllTextAsync(Path.Combine(documentation, "guide.md"), "# Guide\nGreet people politely.\n", Token);
        await File.WriteAllTextAsync(Path.Combine(Workspace, "Sample.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\" />", Token);
        Models.Enqueue(new ScriptedModel(Answer));

        var session = await Client.OpenSessionAsync(new(Workspace, new KnowledgeRequest([documentation], memory)), Token);

        await Client.StartRunAsync(session.Id, TaskRequest.Coding("What does the sample do?"), Token);

        var events = await EventsUntilEndAsync(session.Id);

        events.Should().Contain(happened => happened.Kind == "memoryStored");
        File.Exists(memory).Should().BeTrue();

        // The knowledge reports by itself that it told the model about the project. Nobody counts for it, so its event carries no counts.
        events.Should().ContainSingle(happened => happened.Kind == "knowledgeContextProvided").Which.Counts.Should().BeNull();
        events.Should().ContainSingle(happened => happened.Kind == "modelRequested").Which.Counts.Should().NotBeNull();

        // Documentation without a memory is knowledge as well.
        var other = Directory.CreateDirectory(Path.Combine(Root, "other")).FullName;

        (await Client.OpenSessionAsync(new(other, new KnowledgeRequest([documentation])), Token)).Id.Should().Be("session-2");
    }

    [Fact]
    public async Task Close_Should_StopTheRunThatWorks_AndEndTheEventsAfterItsEnd()
    {
        Models.Enqueue(new ScriptedModel(ScriptedModel.Forever));

        var session = await OpenAsync();

        await Client.StartRunAsync(session.Id, TaskRequest.Coding("What does the sample do?"), Token);

        List<ServiceEvent> events = [];
        TaskCompletionSource first = new(TaskCreationOptions.RunContinuationsAsynchronously);
        var following = Task.Run(
            async () =>
            {
                // The events end by themselves: the session is closed after the end of its run.
                await foreach (var happened in Client.FollowAsync(session.Id, 0, Token))
                {
                    events.Add(happened);
                    first.TrySetResult();
                }
            },
            Token);

        await first.Task.WaitAsync(LongestRun, Token);
        await Client.CloseSessionAsync(session.Id, Token);
        await following.WaitAsync(LongestRun, Token);

        events[^1].Type.Should().Be(ServiceEventTypes.RunEnded);
        events[^1].Result!.Status.Should().Be("cancelled");
    }

    [Fact]
    public async Task Release_Should_CloseASessionThatNobodyUsed()
    {
        var session = await OpenAsync();
        using var http = RawClient();
        using var response = await http.PostAsync($"v1/sessions/{session.Id}/release", null, Token);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync(Token)).Should().Be("""{"closed":true}""");
        (await Client.GetSessionsAsync(Token)).Should().BeEmpty();

        // Whoever still has the session learns that it is gone, and opens another one.
        Func<Task>[] late =
        [
            () => Client.StartRunAsync(session.Id, TaskRequest.Message("What does the sample do?"), Token),
            () => Client.UpdateSessionSettingsAsync(session.Id, [], Token),
            () => Client.ReleaseSessionAsync(session.Id, Token),
        ];

        foreach (var act in late)
        {
            (await act.Should().ThrowAsync<AgentServiceException>()).WithMessage("The agent service has no open session 'session-1'.")
                .Which.Status.Should().Be(HttpStatusCode.NotFound);
        }

        var (next, opened) = await Client.JoinSessionAsync(new(Workspace), Token);

        opened.Should().BeTrue();
        next.Id.Should().Be("session-2");
        (await Client.ReleaseSessionAsync(next.Id, Token)).Should().BeTrue();
    }

    [Fact]
    public async Task Release_Should_LeaveASessionOpen_InWhichAnotherClientStartedARun()
    {
        TaskCompletionSource<LanguageModelResponse> answer = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Func<CancellationToken, Task<LanguageModelResponse>> held = answer.Task.WaitAsync;
        Models.Enqueue(new ScriptedModel(held));

        var session = await OpenAsync();
        var other = ClientOf(Host, "other");
        var run = await other.StartRunAsync(session.Id, TaskRequest.Message("What does the sample do?"), Token);

        (await Client.ReleaseSessionAsync(session.Id, Token)).Should().BeFalse();

        // The run of the other client works on, and its conversation is there after its end as well.
        answer.SetResult(new(Answer, FinishReason.Stop, new TokenUsage(10, 5)));

        var end = (await EventsUntilEndAsync(session.Id, client: other))[^1];

        end.Run.Should().Be(run.Id);
        end.Result!.Status.Should().Be("succeeded");
        (await Client.ReleaseSessionAsync(session.Id, Token)).Should().BeFalse();
        (await Client.GetSessionAsync(session.Id, Token)).Runs.Should().ContainSingle().Which.Id.Should().Be(run.Id);
    }

    [Fact]
    public async Task Release_Should_LeaveASessionOpen_WithTheSettingsThatSomebodyChoseForIt()
    {
        var session = await OpenAsync();

        await Client.UpdateSessionSettingsAsync(session.Id, mode("automatic"), Token);

        (await Client.ReleaseSessionAsync(session.Id, Token)).Should().BeFalse();
        (await Client.GetSessionSettingsAsync(session.Id, Token)).Changes.ToJsonString().Should().Be("""{"permissions":{"mode":"automatic"}}""");

        // A session with the settings of the service again has nothing that would be lost.
        await Client.UpdateSessionSettingsAsync(session.Id, mode(null), Token);

        (await Client.ReleaseSessionAsync(session.Id, Token)).Should().BeTrue();

        static JsonObject mode(string? value) => new() { ["permissions"] = new JsonObject { ["mode"] = value } };
    }

    [Fact]
    public async Task Open_Should_Conflict_WhileTheSessionOfTheWorkspaceIsBeingClosed()
    {
        TaskCompletionSource called = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);

        // The model holds its answer back until the test releases it, as a build that takes a while holds back the end of a stopped run.
        Func<CancellationToken, Task<LanguageModelResponse>> held = async cancellationToken =>
        {
            called.TrySetResult();
            await release.Task;
            cancellationToken.ThrowIfCancellationRequested();

            throw new InvalidOperationException("The run was not stopped.");
        };

        Models.Enqueue(new ScriptedModel(held));

        var session = await OpenAsync();

        await Client.StartRunAsync(session.Id, TaskRequest.Coding("What does the sample do?"), Token);
        await called.Task.WaitAsync(LongestRun, Token);

        var closing = Client.CloseSessionAsync(session.Id, Token);

        while ((await Client.GetSessionsAsync(Token)).Count > 0)
        {
            await Task.Delay(20, Token);
        }

        // The session is gone from the list, and its run has not ended yet: a second session on the workspace would change the same files.
        var again = () => OpenAsync();
        var join = () => Client.JoinSessionAsync(new(Workspace), Token);

        foreach (var act in (Func<Task>[])[again, join])
        {
            (await act.Should().ThrowAsync<AgentServiceException>())
                .WithMessage($"The workspace '{Path.GetFullPath(Workspace)}' is still used by the session 'session-1', which is being closed.*")
                .Which.Status.Should().Be(HttpStatusCode.Conflict);
        }

        (await Client.FindSessionAsync(Workspace, Token)).Should().BeNull();
        closing.IsCompleted.Should().BeFalse();

        release.SetResult();

        await closing.WaitAsync(LongestRun, Token);
        (await OpenAsync()).Id.Should().Be("session-2");
    }

    [Fact]
    public async Task Client_Should_NeedANameForASession_AndAPathForAWorkspace()
    {
        var get = () => Client.GetSessionAsync(" ", Token);
        var find = () => Client.FindSessionAsync(" ", Token);
        var join = () => Client.JoinSessionAsync(null!, Token);

        await get.Should().ThrowAsync<ArgumentException>();
        await find.Should().ThrowAsync<ArgumentException>();
        await join.Should().ThrowAsync<ArgumentNullException>();
    }
}
