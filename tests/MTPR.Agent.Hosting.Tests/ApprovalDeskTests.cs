using System.Text.Json.Nodes;
using MTPR.Agent.Core.Models.Repositories;
using MTPR.Agent.Hosting.Tests.TestDoubles;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Hosting.Tests;

public sealed class ApprovalDeskTests : UnitTest
{
    private static readonly DateTimeOffset now = new(2026, 12, 16, 12, 0, 0, TimeSpan.Zero);

    private readonly SessionEventLog log = new(new FixedTimeProvider(now));
    private readonly List<(string Kind, JsonObject Data)> audit = [];

    [Fact]
    public async Task Request_Should_BecomeAnEvent_AndWaitForTheFirstAnswer()
    {
        var desk = deskWaiting(TimeSpan.FromMinutes(10));

        var asking = desk.RequestApprovalAsync("write_file", "Write 'a.txt'.", Token);
        var request = log.After(0).OfType<ApprovalRequestedEvent>().Single().Request;

        request.Should().Be(new ApprovalRequest("run-1-approval-1", "run-1", "write_file", "Write 'a.txt'.", now, now.AddMinutes(10)));
        desk.Pending.Should().Equal(request);
        asking.IsCompleted.Should().BeFalse();

        desk.Answer(request.Id, approved: true, "console").Should().Be(ApprovalAnswerOutcome.Accepted);
        (await asking).Should().BeTrue();

        // The first answer decides; a later one comes too late.
        desk.Answer(request.Id, approved: false, "desktop").Should().Be(ApprovalAnswerOutcome.NotWaiting);
        desk.Pending.Should().BeEmpty();
        log.After(1).Should().Equal(new ApprovalAnsweredEvent(2, now, "run-1", "run-1-approval-1", true, "console"));
        audit.Should().ContainSingle();
        audit[0].Kind.Should().Be("session.approval.answered");
        audit[0].Data.ToJsonString().Should().Be("""{"approval":"run-1-approval-1","action":"write_file","approved":true,"client":"console"}""");
    }

    [Fact]
    public async Task Request_Should_ShowTheChangesThatItIsAbout()
    {
        var desk = deskWaiting(TimeSpan.FromMinutes(10));
        FileChange change = new("a.txt", FileChangeType.Modified, 1, 1, "@@ -1 +1 @@\n-old\n+new\n");

        var asking = desk.RequestApprovalAsync("write_file", "Write 'a.txt'.", [change], Token);

        desk.Pending.Single().Changes.Should().Equal(change);
        log.After(0).OfType<ApprovalRequestedEvent>().Single().Request.Changes.Should().Equal(change);
        desk.Answer("run-1-approval-1", approved: true, "desktop").Should().Be(ApprovalAnswerOutcome.Accepted);
        (await asking).Should().BeTrue();
    }

    [Fact]
    public async Task Request_Should_BeDenied_WhenTheAnswerDeniesIt()
    {
        var desk = deskWaiting(TimeSpan.FromMinutes(10));

        var asking = desk.RequestApprovalAsync("run_command", "Run 'git stash'.", Token);

        desk.Answer("run-1-approval-1", approved: false, "console").Should().Be(ApprovalAnswerOutcome.Accepted);
        (await asking).Should().BeFalse();
        audit.Single().Data["approved"]!.GetValue<bool>().Should().BeFalse();
    }

    [Fact]
    public async Task Request_Should_CountAsDenied_WhenNobodyAnswersInTime()
    {
        var desk = deskWaiting(TimeSpan.FromMilliseconds(50));

        var approved = await desk.RequestApprovalAsync("delete_file", "Delete 'a.txt'.", Token).WaitAsync(TimeSpan.FromSeconds(30), Token);

        approved.Should().BeFalse();
        log.After(1).Should().Equal(new ApprovalExpiredEvent(2, now, "run-1", "run-1-approval-1"));
        audit.Should().ContainSingle();
        audit[0].Kind.Should().Be("session.approval.expired");
        audit[0].Data.ToJsonString().Should().Be("""{"approval":"run-1-approval-1","action":"delete_file"}""");
        desk.Answer("run-1-approval-1", approved: true, "console").Should().Be(ApprovalAnswerOutcome.NotWaiting);
    }

    [Fact]
    public async Task Request_Should_WaitUntilItIsAnswered_WhenItWaitsWithoutEnd()
    {
        var desk = deskWaiting(Timeout.InfiniteTimeSpan);

        var asking = desk.RequestApprovalAsync("git", "Commit 2 files.", Token);

        desk.Pending.Single().ExpiresAt.Should().BeNull();
        await Task.Delay(100, Token);
        asking.IsCompleted.Should().BeFalse();
        desk.Answer("run-1-approval-1", approved: true, "console").Should().Be(ApprovalAnswerOutcome.Accepted);
        (await asking).Should().BeTrue();
    }

    [Fact]
    public async Task Request_Should_TakeNoAnswer_AfterItsRunStopped()
    {
        var desk = deskWaiting(TimeSpan.FromMinutes(10));
        using CancellationTokenSource stopping = new();

        var asking = desk.RequestApprovalAsync("write_file", "Write 'a.txt'.", stopping.Token);

        await stopping.CancelAsync();

        var waiting = async () => await asking;

        await waiting.Should().ThrowAsync<OperationCanceledException>();
        desk.Pending.Should().BeEmpty();
        desk.Answer("run-1-approval-1", approved: true, "console").Should().Be(ApprovalAnswerOutcome.NotWaiting);
        audit.Should().BeEmpty();
        log.LastSequence.Should().Be(1, "a request that stopped with its run is neither answered nor expired");
    }

    [Fact]
    public async Task Requests_Should_BeNumberedInTheirRun_AndAnsweredByTheirNumber()
    {
        var desk = deskWaiting(TimeSpan.FromMinutes(10));

        var first = desk.RequestApprovalAsync("write_file", "Write 'a.txt'.", Token);
        var second = desk.RequestApprovalAsync("write_file", "Write 'b.txt'.", Token);

        desk.Pending.Select(request => request.Id).Should().Equal("run-1-approval-1", "run-1-approval-2");
        desk.Answer("run-1-approval-2", approved: false, "console").Should().Be(ApprovalAnswerOutcome.Accepted);
        desk.Answer("run-1-approval-1", approved: true, "console").Should().Be(ApprovalAnswerOutcome.Accepted);
        desk.Answer("run-1-approval-9", approved: true, "console").Should().Be(ApprovalAnswerOutcome.NotFound);

        (await first).Should().BeTrue();
        (await second).Should().BeFalse();
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private ApprovalDesk deskWaiting(TimeSpan timeout) => new(log, "run-1", timeout, new FixedTimeProvider(now), (kind, data) => audit.Add((kind, data)));
}
