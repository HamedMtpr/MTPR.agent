using System.Net;
using System.Net.Http.Json;
using MTPR.Agent.Client;
using MTPR.Agent.Service.Tests.TestDoubles;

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
    public async Task Open_Should_TakeOnlyFullPaths()
    {
        // The service and its client can have different current directories, so a relative path could name another directory than the user meant.
        var workspace = () => Client.OpenSessionAsync(new("workspace"), Token);
        var documentation = () => Client.OpenSessionAsync(new(Workspace, new KnowledgeRequest(["docs"])), Token);
        var memory = () => Client.OpenSessionAsync(new(Workspace, new KnowledgeRequest([], "memory.json")), Token);
        var checkpoints = () => Client.OpenSessionAsync(new(Workspace, Checkpoints: "checkpoints"), Token);

        (await workspace.Should().ThrowAsync<AgentServiceException>())
            .WithMessage("The workspace 'workspace' is not given as a full path on the machine of the service.")
            .Which.Status.Should().Be(HttpStatusCode.BadRequest);
        (await documentation.Should().ThrowAsync<AgentServiceException>()).WithMessage("The directory of the documentation 'docs' *");
        (await memory.Should().ThrowAsync<AgentServiceException>()).WithMessage("The memory file 'memory.json' *");
        (await checkpoints.Should().ThrowAsync<AgentServiceException>()).WithMessage("The checkpoint directory 'checkpoints' *");
        (await Client.GetSessionsAsync(Token)).Should().BeEmpty();
    }

    [Fact]
    public async Task Open_Should_GiveTheRunsTheKnowledgeOfTheWorkspace()
    {
        var documentation = Directory.CreateDirectory(Path.Combine(Root, "docs")).FullName;
        var memory = Path.Combine(Root, "memory.json");

        await File.WriteAllTextAsync(Path.Combine(documentation, "guide.md"), "# Guide\nGreet people politely.\n", Token);
        Models.Enqueue(new ScriptedModel(Answer));

        var session = await Client.OpenSessionAsync(new(Workspace, new KnowledgeRequest([documentation], memory)), Token);

        await Client.StartRunAsync(session.Id, TaskRequest.Coding("What does the sample do?"), Token);

        var events = await EventsUntilEndAsync(session.Id);

        events.Should().Contain(happened => happened.Kind == "memoryStored");
        File.Exists(memory).Should().BeTrue();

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
    public async Task Client_Should_NeedANameForASession()
    {
        var get = () => Client.GetSessionAsync(" ", Token);

        await get.Should().ThrowAsync<ArgumentException>();
    }
}
