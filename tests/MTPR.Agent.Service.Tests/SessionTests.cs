using System.Net;
using System.Net.Http.Json;
using MTPR.Agent.Client;
using MTPR.Agent.Core.Models;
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

        (await again.Should().ThrowAsync<AgentServiceException>())
            .WithMessage($"The workspace '{Path.GetFullPath(Workspace)}' is still used by the session 'session-1', which is being closed.*")
            .Which.Status.Should().Be(HttpStatusCode.Conflict);
        closing.IsCompleted.Should().BeFalse();

        release.SetResult();

        await closing.WaitAsync(LongestRun, Token);
        (await OpenAsync()).Id.Should().Be("session-2");
    }

    [Fact]
    public async Task Client_Should_NeedANameForASession()
    {
        var get = () => Client.GetSessionAsync(" ", Token);

        await get.Should().ThrowAsync<ArgumentException>();
    }
}
