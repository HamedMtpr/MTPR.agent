using System.Net;
using System.Text.RegularExpressions;
using MTPR.Agent.Cli.CommandLine;
using MTPR.Agent.Cli.Following;
using MTPR.Agent.Cli.Tests.TestDoubles;
using MTPR.Agent.Client;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Cli.Tests;

public sealed class RunFollowerTests : UnitTest, IDisposable
{
    private const string approvals = "POST v1/sessions/session-1/runs/run-1/approvals/";

    private readonly ScriptedService service = new();
    private readonly WatchedWriter output = new();
    private readonly BlockingReader input = new();
    private readonly AgentServiceClient client;

    public RunFollowerTests()
    {
        client = new(ScriptedService.Handshake, "console", service) { ReconnectAttempts = 0 };
    }

    public void Dispose()
    {
        client.Dispose();
        output.Dispose();
        input.Dispose();
    }

    [Fact]
    public async Task Follower_Should_TellTheUser_WhenAnotherClientAnsweredFirst()
    {
        var following = followAsync(ApprovalMode.Ask);

        await service.StartedAsync();
        await service.RequestedAsync("run-1-approval-1");
        await output.WaitForAsync("Approve run-1-approval-1 (read_file)? [y/N] ");
        await service.AnsweredAsync("run-1-approval-1", approved: false, "desktop");
        await output.WaitForAsync("Approval run-1-approval-1 denied by desktop.");

        input.Give("y");

        await output.WaitForAsync("Approval run-1-approval-1 was decided already; the answer is not used.");
        await service.EndedAsync();

        (await following).Status.Should().Be("succeeded");
        service.Commands.Should().BeEmpty();
    }

    [Fact]
    public async Task Follower_Should_TellTheUser_WhenTheServiceTookAnotherAnswerFirst()
    {
        service.AnswerStatus = HttpStatusCode.Conflict;

        var following = followAsync(ApprovalMode.Ask);

        await service.StartedAsync();
        await service.RequestedAsync("run-1-approval-1");
        await output.WaitForAsync("[y/N] ");

        var arrived = service.CommandArrived.Task;

        input.Give(" YES ");

        await arrived;
        await output.WaitForAsync("Approval run-1-approval-1 was decided already; the answer is not used.");
        await service.AnsweredAsync("run-1-approval-1", approved: false, "desktop");
        await service.EndedAsync();
        await following;

        service.Commands.Should().Equal(approvals + """run-1-approval-1 {"approved":true}""");
    }

    [Fact]
    public async Task Follower_Should_NotAnswerTheNextRequest_WithALineThatWasWrittenForAnEarlierOne()
    {
        var following = followAsync(ApprovalMode.Ask);

        await service.StartedAsync();
        await service.RequestedAsync("run-1-approval-1");
        await output.WaitForAsync("Approve run-1-approval-1");

        // Another client decides the first request, and the run asks the next one, while the user still writes the line for the first.
        await service.AnsweredAsync("run-1-approval-1", approved: true, "desktop");
        await service.RequestedAsync("run-1-approval-2");
        await output.WaitForAsync("Approve run-1-approval-2");

        input.Give("y");

        // The line answers no request: the user is told so and asked again, and only the next line answers the second request.
        await output.WaitForAsync("Approval run-1-approval-1 was decided already; the answer is not used.");

        var arrived = service.CommandArrived.Task;

        input.Give("n");

        await arrived;
        await service.EndedAsync();
        await following;

        service.Commands.Should().Equal(approvals + """run-1-approval-2 {"approved":false}""");
        Regex.Count(output.ToString(), Regex.Escape("Approve run-1-approval-2 (read_file)? [y/N] ")).Should().Be(2);
    }

    [Fact]
    public async Task Follower_Should_DenyTheNextRequest_WithoutAsking_WhenTheInputEndedAfterAnotherClientDecidedTheFirst()
    {
        var following = followAsync(ApprovalMode.Ask);

        await service.StartedAsync();
        await service.RequestedAsync("run-1-approval-1");
        await output.WaitForAsync("Approve run-1-approval-1");
        await service.AnsweredAsync("run-1-approval-1", approved: true, "desktop");
        await output.WaitForAsync("Approval run-1-approval-1 approved by desktop.");

        input.Give(null);

        await output.WaitForAsync("The input ended, so every request for approval is denied from now on.");

        var arrived = service.CommandArrived.Task;

        await service.RequestedAsync("run-1-approval-2");
        await arrived;
        await service.EndedAsync();
        await following;

        service.Commands.Should().Equal(approvals + """run-1-approval-2 {"approved":false}""");
        output.ToString().Should().NotContain("Approve run-1-approval-2").And.NotContain("was decided already");
    }

    [Fact]
    public async Task Follower_Should_DenyEveryRequest_OnceTheInputEnded()
    {
        var following = followAsync(ApprovalMode.Ask);

        await service.StartedAsync();
        await service.RequestedAsync("run-1-approval-1");
        await output.WaitForAsync("Approve run-1-approval-1");

        var first = service.CommandArrived.Task;

        input.Give(null);
        await first;

        var second = service.CommandArrived.Task;

        await service.RequestedAsync("run-1-approval-2");
        await second;
        await service.EndedAsync();
        await following;

        service.Commands.Should().Equal(approvals + """run-1-approval-1 {"approved":false}""", approvals + """run-1-approval-2 {"approved":false}""");
        output.ToString().Should().Contain("The input ended, so every request for approval is denied from now on.").And.NotContain("Approve run-1-approval-2");
    }

    [Fact]
    public async Task Follower_Should_Fail_WhenTheServiceRefusesAnAnswer()
    {
        service.AnswerStatus = HttpStatusCode.InternalServerError;

        var following = followAsync(ApprovalMode.Yes);

        await service.StartedAsync();
        await service.RequestedAsync("run-1-approval-1");

        var act = () => following;

        (await act.Should().ThrowAsync<AgentServiceException>()).Which.Status.Should().Be(HttpStatusCode.InternalServerError);
    }

    [Fact]
    public async Task Follower_Should_Fail_WhenTheEventsEndBeforeTheEndOfTheRun()
    {
        var following = followAsync(ApprovalMode.Ask);

        await service.StartedAsync();
        await service.OtherRunAsync();
        await service.BreakAsync();

        var act = () => following;

        (await act.Should().ThrowAsync<CommandException>()).WithMessage("The events of the session session-1 ended before the end of the run run-1.");
        output.ToString().Should().NotContain("Another run.");
    }

    [Fact]
    public async Task Follower_Should_StopTheRun_WhenTheUserAsks_AndFollowItToItsEnd()
    {
        using CancellationTokenSource stop = new();

        var following = followAsync(ApprovalMode.Ask, stop);

        await service.StartedAsync();
        await output.WaitForAsync("Run run-1 started");

        var arrived = service.CommandArrived.Task;

        await stop.CancelAsync();
        await arrived;
        await output.WaitForAsync("Stopping run-1.");
        await service.EndedAsync("cancelled");

        (await following).Status.Should().Be("cancelled");
        service.Commands.Should().Equal("POST v1/sessions/session-1/runs/run-1/stop");
    }

    private Task<ResultInfo> followAsync(ApprovalMode mode, CancellationTokenSource? stop = null) =>
        new RunFollower(client, new EventPrinter(output), input, mode).FollowAsync("session-1", "run-1", 0, stop?.Token ?? CancellationToken.None);
}
