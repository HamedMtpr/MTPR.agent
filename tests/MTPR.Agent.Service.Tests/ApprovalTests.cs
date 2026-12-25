using System.Net;
using MTPR.Agent.Client;
using MTPR.Agent.Service.Tests.TestDoubles;

namespace MTPR.Agent.Service.Tests;

public sealed class ApprovalTests : ServiceTest
{
    private static readonly string readReadme = ScriptedModel.ToolCall("read_file", """{"path":"README.md"}""");

    [Fact]
    public async Task Approval_Should_BeDecidedByTheFirstAnswer_AndTheAuditLogShouldNameItsClient()
    {
        await AskBeforeReadingAsync(Client);
        Models.Enqueue(new ScriptedModel(readReadme, Answer));

        var session = await OpenAsync();
        var run = await Client.StartRunAsync(session.Id, TaskRequest.Coding("Read the README."), Token);
        var approval = (await FirstAsync(session.Id, ServiceEventTypes.ApprovalRequested)).Approval!;

        approval.Id.Should().Be("run-1-approval-1");
        approval.Run.Should().Be("run-1");
        approval.Action.Should().Be("read_file");
        approval.Details.Should().Contain("README.md");
        approval.ExpiresAt.Should().Be(approval.RequestedAt.AddMinutes(10));
        approval.Changes.Should().BeEmpty();
        (await Client.GetRunAsync(session.Id, run.Id, Token)).PendingApprovals.Should().ContainSingle().Which.Should().BeEquivalentTo(approval);

        // Any client that holds the secret may answer, and the first answer decides.
        var console = ClientOf(Host, "console");

        (await console.AnswerAsync(session.Id, run.Id, approval.Id, approved: true, Token)).Outcome.Should().Be("accepted");

        var late = () => Client.AnswerAsync(session.Id, run.Id, approval.Id, approved: false, Token);
        var unknown = () => Client.AnswerAsync(session.Id, run.Id, "run-1-approval-9", approved: true, Token);

        (await late.Should().ThrowAsync<AgentServiceException>()).WithMessage("The request for approval 'run-1-approval-1' does not wait for an answer any more.")
            .Which.Status.Should().Be(HttpStatusCode.Conflict);
        (await unknown.Should().ThrowAsync<AgentServiceException>()).WithMessage("The run 'run-1' has no request for approval 'run-1-approval-9'.")
            .Which.Status.Should().Be(HttpStatusCode.NotFound);

        var events = await EventsUntilEndAsync(session.Id);
        var answered = events.Single(happened => happened.Type == ServiceEventTypes.ApprovalAnswered);

        answered.Should().BeEquivalentTo(new { Run = "run-1", ApprovalId = approval.Id, Approved = true, Client = "console" });
        events.Single(happened => happened.Type == ServiceEventTypes.ApprovalRequested).Approval.Should().BeEquivalentTo(approval);
        events[^1].Result!.Status.Should().Be("succeeded");
        AuditEntries().Single(entry => entry.GetProperty("kind").GetString() == "session.approval.answered")
            .GetProperty("data").GetProperty("client").GetString().Should().Be("console");
    }

    [Fact]
    public async Task Approval_Should_CountAsDenied_WhenNobodyAnswersInTime()
    {
        var host = await StartAsync(OptionsOf("expiring") with { ApprovalTimeout = TimeSpan.FromSeconds(1) });
        var client = ClientOf(host);

        await AskBeforeReadingAsync(client);
        Models.Enqueue(new ScriptedModel(readReadme, Answer));

        var session = await client.OpenSessionAsync(new(Workspace), Token);

        await client.StartRunAsync(session.Id, TaskRequest.Coding("Read the README."), Token);

        var events = await EventsUntilEndAsync(session.Id, client: client);
        var asked = events.Single(happened => happened.Type == ServiceEventTypes.ApprovalRequested).Approval!;

        asked.ExpiresAt.Should().Be(asked.RequestedAt.AddSeconds(1));
        events.Should().ContainSingle(happened => happened.Type == ServiceEventTypes.ApprovalExpired)
            .Which.Should().BeEquivalentTo(new { Run = "run-1", ApprovalId = asked.Id });
        events.Should().Contain(happened => happened.Kind == "permissionDenied");
        (await client.GetServiceAsync(Token)).ApprovalTimeoutSeconds.Should().Be(1);
        AuditEntries(Path.Combine(Root, "expiring")).Should().Contain(entry => entry.GetProperty("kind").GetString() == "session.approval.expired");
    }

    [Fact]
    public async Task Approval_Should_TakeNoAnswer_WhenItsRunStopped()
    {
        await AskBeforeReadingAsync(Client);
        Models.Enqueue(new ScriptedModel(readReadme, Answer));

        var session = await OpenAsync();
        var run = await Client.StartRunAsync(session.Id, TaskRequest.Coding("Read the README."), Token);
        var approval = (await FirstAsync(session.Id, ServiceEventTypes.ApprovalRequested)).Approval!;

        await Client.StopRunAsync(session.Id, run.Id, Token);
        (await EventsUntilEndAsync(session.Id))[^1].Result!.Status.Should().Be("cancelled");

        var act = () => Client.AnswerAsync(session.Id, run.Id, approval.Id, approved: true, Token);

        (await act.Should().ThrowAsync<AgentServiceException>()).Which.Status.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Client_Should_NeedTheRequestThatItAnswers()
    {
        var act = () => Client.AnswerAsync("session-1", "run-1", " ", approved: true, Token);

        await act.Should().ThrowAsync<ArgumentException>();
    }
}
