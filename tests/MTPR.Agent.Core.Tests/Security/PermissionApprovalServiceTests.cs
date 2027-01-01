using MTPR.Agent.Core.Abstractions.Auditing;
using MTPR.Agent.Core.Models.Security;
using MTPR.Agent.Core.Monitoring;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Security;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tools;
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
    public async Task RequestApprovalAsync_Should_ShowTheUserTheChanges_WithoutSecrets()
    {
        const string secret = "sk-live-1234567890";
        var user = new RecordingApprovalService();
        var monitor = new RunMonitor(new SpyAgentLogger(), new ProductionOptions(auditLog: audit, secrets: new SecretRedactor([secret])));
        var service = new PermissionApprovalService(user, evaluator(PermissionMode.Default), scope, monitor);

        await service.RequestApprovalAsync(
            "write_file",
            "Write 25 characters to 'a.txt'.",
            [FileChanges.Added("a.txt", $"key = {secret}\n")],
            TestContext.Current.CancellationToken);

        user.Changes.Should().ContainSingle().Which.Should().Equal(FileChanges.Added("a.txt", $"key = {SecretRedactor.Replacement}\n"));
    }

    [Fact]
    public async Task RequestApprovalAsync_Should_ShowTheUserWhatAScreenWouldHide()
    {
        const string secret = "sk-live-1234567890";
        const string command = $"git status \u202E{secret}\u001B[2K";
        var user = new RecordingApprovalService();
        var monitor = new RunMonitor(new SpyAgentLogger(), new ProductionOptions(auditLog: audit, secrets: new SecretRedactor([secret])));
        var service = new PermissionApprovalService(user, evaluator(PermissionMode.Default), scope, monitor);

        await service.RequestApprovalAsync(
            "run_command",
            $"Run '{command}'.\r\nIt has two lines.",
            [FileChanges.Moved("a\u200B.txt", "b\u202Etxt.exe")],
            TestContext.Current.CancellationToken);

        // Otherwise a command or a file could look like another one than the one that is approved.
        user.Requests.Should().Equal(("run_command", $"Run 'git status <U+202E>{SecretRedactor.Replacement}<U+001B>[2K'.\nIt has two lines."));
        var change = user.Changes.Should().ContainSingle().Which.Should().ContainSingle().Which;
        change.Path.Should().Be("b<U+202E>txt.exe");
        change.OldPath.Should().Be("a<U+200B>.txt");
    }

    [Fact]
    public async Task RequestApprovalAsync_Should_ShowNoChanges_When_TheRequestNamesNone()
    {
        var user = new RecordingApprovalService();

        await create(user, PermissionMode.Default).RequestApprovalAsync("run_command", "Run 'npm test'.", TestContext.Current.CancellationToken);

        user.Changes.Should().ContainSingle().Which.Should().BeEmpty();
    }

    [Fact]
    public async Task RequestApprovalAsync_Should_AskAHostThatShowsOnlyText_WithTheDescriptionAlone()
    {
        var user = new StubApprovalService(approved: true);
        var service = new PermissionApprovalService(
            user,
            evaluator(PermissionMode.Default),
            scope,
            new RunMonitor(new SpyAgentLogger(), new ProductionOptions(auditLog: audit)));

        var actual = await service.RequestApprovalAsync(
            "write_file",
            "Write 5 characters to 'a.txt'.",
            [FileChanges.Added("a.txt", "hello")],
            TestContext.Current.CancellationToken);

        actual.Should().BeTrue();
        user.RequestCount.Should().Be(1);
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

    [Theory]
    [InlineData(PermissionDecision.Allow, PermissionDecision.Deny, PermissionDecision.Deny)]
    [InlineData(PermissionDecision.Ask, PermissionDecision.Deny, PermissionDecision.Deny)]
    [InlineData(PermissionDecision.Allow, PermissionDecision.Ask, PermissionDecision.Ask)]
    [InlineData(PermissionDecision.Ask, PermissionDecision.Ask, null)]
    [InlineData(PermissionDecision.Ask, PermissionDecision.Allow, null)]
    [InlineData(PermissionDecision.Allow, PermissionDecision.Allow, null)]
    public async Task RequestApprovalAsync_Should_FollowTheRuleForAFile_When_ItRestrictsMoreThanTheDecisionAboutTheCall(
        PermissionDecision ofTheCall,
        PermissionDecision ofTheRule,
        PermissionDecision? restriction)
    {
        var user = new RecordingApprovalService(approved: true);
        var service = create(user, PermissionMode.Default, PermissionRule.ForAccess(ToolAccess.Write, ofTheRule, "eng/**"));
        var decided = restriction ?? ofTheCall;

        using (scope.Enter("update_package", ofTheCall))
        {
            var actual = await requestUpgrade(service);

            actual.Should().Be(decided != PermissionDecision.Deny);
            (scope.Current!.Restriction?.Decision).Should().Be(restriction);
        }

        user.Requests.Should().HaveCount(decided == PermissionDecision.Ask ? 1 : 0);
        audit.Only("approval.answered").Data["decidedBy"]!.GetValue<string>().Should().Be(decided == PermissionDecision.Ask ? "user" : "permissions");
    }

    [Fact]
    public async Task RequestApprovalAsync_Should_FollowTheRuleForAFile_AlsoOutsideOfACall()
    {
        var user = new RecordingApprovalService(approved: true);
        var service = create(user, PermissionMode.Autonomous, PermissionRule.ForAccess(ToolAccess.Write, PermissionDecision.Deny, "eng/**"));

        (await requestUpgrade(service)).Should().BeFalse();

        user.Requests.Should().BeEmpty();
    }

    [Theory]
    [InlineData(PermissionDecision.Ask, 1)]
    [InlineData(PermissionDecision.Allow, 0)]
    public async Task RequestApprovalAsync_Should_ApproveNothing_AfterAnAnswerThatCouldNotBeRecorded(PermissionDecision decision, int questions)
    {
        var user = new RecordingApprovalService(approved: true);
        var log = ThrowingAuditLog.AtTheFirst("approval.answered");
        var service = create(user, PermissionMode.Default, log);
        var act = () => service.RequestApprovalAsync("write_file", "Write 5 characters to 'a.txt'.", TestContext.Current.CancellationToken);

        using (scope.Enter("write_file", decision))
        {
            await act.Should().ThrowAsync<IOException>().WithMessage("The audit log cannot be written.");
            await act.Should().ThrowAsync<IOException>().WithMessage("The audit log cannot be written.");
        }

        // The user is not asked for something that will not happen whatever the answer is.
        user.Requests.Should().HaveCount(questions);
        log.Kinds.Should().BeEmpty();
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

    private static Task<bool> requestUpgrade(PermissionApprovalService service) => service.RequestApprovalAsync(
        "update_package",
        "Change package 'Serilog' from 3.1.0 to 3.1.1 in eng/Versions.props.",
        [FileChanges.Modified("eng/Versions.props", "3.1.0", "3.1.1")],
        TestContext.Current.CancellationToken);

    private PermissionApprovalService create(RecordingApprovalService user, PermissionMode mode, params PermissionRule[] rules) =>
        create(user, mode, audit, rules);

    private PermissionApprovalService create(RecordingApprovalService user, PermissionMode mode, IAuditLog auditLog, params PermissionRule[] rules) =>
        new(user, evaluator(mode, rules), scope, new RunMonitor(new SpyAgentLogger(), new ProductionOptions(auditLog: auditLog)));

    private static PermissionEvaluator evaluator(PermissionMode mode, params PermissionRule[] rules) =>
        new(new PermissionOptions(mode, rules), Path.GetTempPath(), new HashSet<string>());
}
