using MTPR.Agent.Core.Models.Security;
using MTPR.Agent.Core.Monitoring;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Security;
using MTPR.Agent.Core.Tests.TestDoubles;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Security;

public sealed class PermissionApprovalServiceTests : UnitTest
{
    private readonly RecordingAuditLog audit = new();
    private readonly PermissionScope scope = new();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RequestApprovalAsync_Should_AskTheUser_When_TheRunningCallNeedsApproval(bool answer)
    {
        var user = new RecordingApprovalService(answer);
        var service = create(user, PermissionMode.Default);

        using (scope.Enter("write_file", PermissionDecision.Ask))
        {
            var actual = await service.RequestApprovalAsync("write_file", "Write 5 characters to 'a.txt'.", TestContext.Current.CancellationToken);

            actual.Should().Be(answer);
        }

        user.Requests.Should().Equal(("write_file", "Write 5 characters to 'a.txt'."));
        audit.Only("approval.answered").Data.ToJsonString().Should().Be(
            $$"""{"action":"write_file","details":"Write 5 characters to \u0027a.txt\u0027.","decidedBy":"user","approved":{{(answer ? "true" : "false")}}}""");
    }

    [Fact]
    public async Task RequestApprovalAsync_Should_ApproveWithoutTheUser_When_TheRunningCallIsAllowed()
    {
        var user = new RecordingApprovalService(approved: false);
        var service = create(user, PermissionMode.Default);

        using (scope.Enter("write_file", PermissionDecision.Allow))
        {
            (await service.RequestApprovalAsync("write_file", "Write 5 characters to 'a.txt'.", TestContext.Current.CancellationToken)).Should().BeTrue();
        }

        user.Requests.Should().BeEmpty();
        audit.Only("approval.answered").Data["decidedBy"]!.GetValue<string>().Should().Be("permissions");
    }

    [Fact]
    public async Task RequestApprovalAsync_Should_DecideARequestOfAnotherActionByItsOwnName()
    {
        var user = new RecordingApprovalService(approved: true);
        var service = create(user, PermissionMode.Default);

        // Completing a task is allowed, which says nothing about evaluating a project for it.
        using (scope.Enter("complete_task", PermissionDecision.Allow))
        {
            (await service.RequestApprovalAsync("evaluate_project", "Evaluate MSBuild compile items in 'App.csproj'.", TestContext.Current.CancellationToken)).Should().BeTrue();
        }

        user.Requests.Should().Equal(("evaluate_project", "Evaluate MSBuild compile items in 'App.csproj'."));
    }

    [Fact]
    public async Task RequestApprovalAsync_Should_DecideARequestOutsideOfACallByItsName()
    {
        var user = new RecordingApprovalService(approved: true);
        var allowed = create(user, PermissionMode.Default, PermissionRule.ForTool("evaluate_project", PermissionDecision.Allow));
        var denied = create(user, PermissionMode.ReadOnly);

        (await allowed.RequestApprovalAsync("evaluate_project", "Evaluate.", TestContext.Current.CancellationToken)).Should().BeTrue();
        (await denied.RequestApprovalAsync("evaluate_project", "Evaluate.", TestContext.Current.CancellationToken)).Should().BeFalse();

        user.Requests.Should().BeEmpty();
        audit.Of("approval.answered").Select(entry => entry.Data["approved"]!.GetValue<bool>()).Should().Equal(true, false);
    }

    [Fact]
    public async Task RequestApprovalAsync_Should_AskTheUser_When_TheRequestHasANameThatThePermissionsDoNotKnow()
    {
        var user = new RecordingApprovalService(approved: false);
        var service = create(user, PermissionMode.AcceptEdits);

        (await service.RequestApprovalAsync("generator__confirm", "Overwrite the generated code.", TestContext.Current.CancellationToken)).Should().BeFalse();

        user.Requests.Should().Equal(("generator__confirm", "Overwrite the generated code."));
        audit.Only("approval.answered").Data["decidedBy"]!.GetValue<string>().Should().Be("user");
    }

    [Fact]
    public async Task Scope_Should_GiveTheRunningCallOnlyToItsOwnFlow_AndRestoreTheCallBefore()
    {
        scope.Current.Should().BeNull();

        using (scope.Enter("outer", PermissionDecision.Ask))
        {
            // What starts inside the call sees it, also on another thread.
            var seen = await Task.Run(() => scope.Current?.Tool, TestContext.Current.CancellationToken);

            seen.Should().Be("outer");

            using (scope.Enter("inner", PermissionDecision.Allow))
            {
                scope.Current.Should().Be(new PermissionScope.ActiveCall("inner", PermissionDecision.Allow));
            }

            scope.Current.Should().Be(new PermissionScope.ActiveCall("outer", PermissionDecision.Ask));
        }

        scope.Current.Should().BeNull();
    }

    [Fact]
    public async Task Scope_Should_KeepCallsThatRunAtTheSameTimeApart()
    {
        using var firstEntered = new SemaphoreSlim(0);
        using var secondChecked = new SemaphoreSlim(0);

        var first = Task.Run(
            async () =>
            {
                using (scope.Enter("first", PermissionDecision.Allow))
                {
                    firstEntered.Release();
                    await secondChecked.WaitAsync(TestContext.Current.CancellationToken);

                    return scope.Current?.Tool;
                }
            },
            TestContext.Current.CancellationToken);
        var second = Task.Run(
            async () =>
            {
                await firstEntered.WaitAsync(TestContext.Current.CancellationToken);
                var seen = scope.Current?.Tool;

                secondChecked.Release();

                return seen;
            },
            TestContext.Current.CancellationToken);

        (await second).Should().BeNull();
        (await first).Should().Be("first");
    }

    private PermissionApprovalService create(RecordingApprovalService user, PermissionMode mode, params PermissionRule[] rules) =>
        new(
            user,
            new PermissionEvaluator(new PermissionOptions(mode, rules), Path.GetTempPath(), new HashSet<string>()),
            scope,
            new RunMonitor(new SpyAgentLogger(), new ProductionOptions(auditLog: audit)));
}
