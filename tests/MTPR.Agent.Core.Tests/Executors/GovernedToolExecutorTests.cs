using System.Text.Json;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Auditing;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Executors;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Models.Security;
using MTPR.Agent.Core.Monitoring;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Registries;
using MTPR.Agent.Core.Security;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tools;
using MTPR.Agent.Core.Validators;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Executors;

public sealed class GovernedToolExecutorTests : UnitTest
{
    private const string secret = "sk-live-1234567890";
    private const string pathSchema = """{"type":"object","properties":{"path":{"type":"string"}}}""";

    private readonly SpyAgentLogger logger = new();
    private readonly RecordingAuditLog audit = new();
    private readonly RecordingApprovalService user = new();
    private readonly PermissionScope scope = new();
    private readonly FixedTimeProvider clock = new(new DateTimeOffset(2026, 12, 9, 8, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task ExecuteAsync_Should_RunACallThatIsAllowed_WithoutAskingTheUser()
    {
        var tool = new StubTool("read_file", pathSchema);
        var executor = create([tool]);

        var actual = await executor.ExecuteAsync(call("read_file", """{"path":"src/App.cs"}"""), TestContext.Current.CancellationToken);

        actual.Should().Be(new ToolResult("call-1", ToolStatus.Succeeded, "read_file"));
        tool.ExecutionCount.Should().Be(1);
        user.Requests.Should().BeEmpty();
        var entry = audit.Only("tool.called").Data;

        entry["decision"]!.GetValue<string>().Should().Be("Allow");
        entry["access"]!.GetValue<string>().Should().Be("Read");
        entry["status"]!.GetValue<string>().Should().Be("Succeeded");
    }

    [Fact]
    public async Task ExecuteAsync_Should_NotRunACallThatIsDenied_AndTellTheModelWhy()
    {
        var tool = new StubTool("read_file", pathSchema);
        var executor = create([tool], rules: [PermissionRule.ForAccess(ToolAccess.Read, PermissionDecision.Deny, "**/.env")]);

        var actual = await executor.ExecuteAsync(call("read_file", """{"path":"config/.env"}"""), TestContext.Current.CancellationToken);

        actual.Status.Should().Be(ToolStatus.Denied);
        actual.Content.Should().Be(
            "The permissions do not allow this call. The rule 'deny read access on '**/.env'' describes the call."
            + " Do not repeat the call; go on without it, or say what you need it for.");
        tool.ExecutionCount.Should().Be(0);
        logger.Events.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Kind = AgentEventKind.PermissionDenied, Iteration = 0, Message = $"read_file (call-1): {actual.Content}" });
        audit.Only("tool.called").Data["status"]!.GetValue<string>().Should().Be("Denied");
    }

    [Fact]
    public async Task ExecuteAsync_Should_NameTheDeniedCallInItsEvent_AndTheCallThatItIsAStepOf()
    {
        var executor = create([new StubTool("run_tests")], rules: [PermissionRule.ForTool("run_tests", PermissionDecision.Deny)]);

        await executor.ExecuteAsync(call("run_tests", "{}") with { ParentId = "call-0" }, TestContext.Current.CancellationToken);

        logger.Events.Should().ContainSingle().Which.Call.Should().BeEquivalentTo(new { Id = "call-1", Tool = "run_tests", ParentId = "call-0", Status = (ToolStatus?)null });
    }

    [Fact]
    public async Task ExecuteAsync_Should_AskTheUserBeforeTheCall_When_TheCallDoesNotAskItself()
    {
        var tool = new StubTool("read_file", pathSchema);
        var executor = create([tool], rules: [PermissionRule.ForAccess(ToolAccess.Read, PermissionDecision.Ask, "docs/internal/**")]);

        var actual = await executor.ExecuteAsync(call("read_file", """{"path":"docs/internal/plan.md"}"""), TestContext.Current.CancellationToken);

        actual.Status.Should().Be(ToolStatus.Succeeded);
        user.Requests.Should().Equal(("read_file", """Call the tool 'read_file' with the arguments {"path":"docs/internal/plan.md"}."""));
        audit.Only("approval.answered").Data["approved"]!.GetValue<bool>().Should().BeTrue();
    }

    [Fact]
    public async Task ExecuteAsync_Should_ShowTheUserAllThatTheCallWasGiven_WithoutSecretsAndHiddenCharacters()
    {
        const string mark = "\u202E";
        var query = new string('q', 9_000);
        var executor = create([new StubTool("database__run")], changingTools: ["database__run"]);

        await executor.ExecuteAsync(
            call("database__run", $$"""{"query":"{{query}}","for":"{{mark}}admin {{secret}}"}"""),
            TestContext.Current.CancellationToken);

        user.Requests.Should().Equal(
            ("database__run", $$"""Call the tool 'database__run' with the arguments {"query":"{{query}}","for":"<U+202E>admin [secret removed]"}."""));
    }

    [Fact]
    public async Task ExecuteAsync_Should_CutWhatNobodyReads_BeforeAskingTheUser()
    {
        var executor = create([new StubTool("database__run")], changingTools: ["database__run"]);

        await executor.ExecuteAsync(call("database__run", $$"""{"content":"{{new string('c', 20_000)}}"}"""), TestContext.Current.CancellationToken);

        var details = user.Requests.Should().ContainSingle().Which.Details;
        details.Should().EndWith("cccc [...].");
        details.Length.Should().BeInRange(10_000, 10_100);
    }

    [Fact]
    public async Task ExecuteAsync_Should_NotRunTheCall_When_TheUserDeniesIt()
    {
        var tool = new StubTool("generator__write_code");
        var denying = new RecordingApprovalService(approved: false);
        var executor = create([tool], user: denying, changingTools: ["generator__write_code"]);

        var actual = await executor.ExecuteAsync(call("generator__write_code", "{}"), TestContext.Current.CancellationToken);

        actual.Should().Be(new ToolResult("call-1", ToolStatus.Denied, "The user denied the call of 'generator__write_code'."));
        tool.ExecutionCount.Should().Be(0);
        denying.Requests.Should().ContainSingle();
        logger.Events.Select(agentEvent => agentEvent.Kind).Should().Equal(AgentEventKind.PermissionDenied);
    }

    [Fact]
    public async Task ExecuteAsync_Should_LetABuiltInToolAskByItself_WithItsOwnDescription()
    {
        IApprovalService? approvals = null;
        var tool = new DelegateTool(
            "write_file",
            async (toolCall, token) =>
            {
                var approved = await approvals!.RequestApprovalAsync("write_file", "Write 5 characters to 'a.txt'.", token);

                return new ToolResult(toolCall.Id, approved ? ToolStatus.Succeeded : ToolStatus.Denied, "written");
            },
            pathSchema);
        var executor = create([tool], approvalsOf: service => approvals = service);

        var actual = await executor.ExecuteAsync(call("write_file", """{"path":"a.txt"}"""), TestContext.Current.CancellationToken);

        actual.Status.Should().Be(ToolStatus.Succeeded);
        user.Requests.Should().Equal(("write_file", "Write 5 characters to 'a.txt'."));
    }

    [Fact]
    public async Task ExecuteAsync_Should_AnswerTheRequestOfAnAllowedCall_WithoutTheUser()
    {
        IApprovalService? approvals = null;
        var tool = new DelegateTool(
            "write_file",
            async (toolCall, token) =>
                new ToolResult(toolCall.Id, await approvals!.RequestApprovalAsync("write_file", "Write.", token) ? ToolStatus.Succeeded : ToolStatus.Denied, "written"),
            pathSchema);
        var executor = create([tool], PermissionMode.AcceptEdits, approvalsOf: service => approvals = service);

        var actual = await executor.ExecuteAsync(call("write_file", """{"path":"a.txt"}"""), TestContext.Current.CancellationToken);

        actual.Status.Should().Be(ToolStatus.Succeeded);
        user.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task ExecuteAsync_Should_NotAskTwice_When_ACallThatWasApprovedAsksAgain()
    {
        IApprovalService? approvals = null;
        var tool = new DelegateTool(
            "generator__write_code",
            async (toolCall, token) =>
                new ToolResult(toolCall.Id, await approvals!.RequestApprovalAsync("generator__write_code", "Generate.", token) ? ToolStatus.Succeeded : ToolStatus.Denied, "generated"));
        var executor = create([tool], changingTools: ["generator__write_code"], approvalsOf: service => approvals = service);

        var actual = await executor.ExecuteAsync(call("generator__write_code", "{}"), TestContext.Current.CancellationToken);

        actual.Status.Should().Be(ToolStatus.Succeeded);
        user.Requests.Should().ContainSingle().Which.Details.Should().StartWith("Call the tool 'generator__write_code' with the arguments {}.");
    }

    [Theory]
    [InlineData(PermissionDecision.Deny)]
    [InlineData(PermissionDecision.Ask)]
    [InlineData(PermissionDecision.Allow)]
    public async Task ExecuteAsync_Should_TellTheModelWhoRefusedAChange_OfAFileThatTheToolFoundByItself(PermissionDecision ofTheRule)
    {
        const string ofTheTool = "The user denied changing the version of 'Serilog'.";
        IApprovalService? approvals = null;
        var denying = new RecordingApprovalService(approved: false);
        var tool = new DelegateTool(
            "update_package",
            async (toolCall, token) =>
            {
                var approved = await approvals!.RequestApprovalAsync(
                    "update_package",
                    "Change package 'Serilog'.",
                    [FileChanges.Modified("eng/Versions.props", "3.1.0", "3.1.1")],
                    token);

                return new ToolResult(toolCall.Id, approved ? ToolStatus.Succeeded : ToolStatus.Denied, ofTheTool);
            });
        var executor = create(
            [tool],
            ofTheRule == PermissionDecision.Allow ? PermissionMode.Default : PermissionMode.AcceptEdits,
            [PermissionRule.ForAccess(ToolAccess.Write, ofTheRule, "eng/**")],
            user: denying,
            approvalsOf: service => approvals = service);

        var actual = await executor.ExecuteAsync(call("update_package", """{"name":"Serilog","version":"3.1.1"}"""), TestContext.Current.CancellationToken);

        const string reason = "The rule 'deny write access on 'eng/**'' describes 'eng/Versions.props', which the call would change.";
        var isRefused = ofTheRule == PermissionDecision.Deny;
        var entry = audit.Only("tool.called").Data;

        // The tool cannot tell a rule from the user, and a model that reads that the user said no has no reason to look for another way.
        actual.Should().Be(new ToolResult(
            "call-1",
            ToolStatus.Denied,
            isRefused
                ? $"The permissions do not allow this call. {reason} Do not repeat the call; go on without it, or say what you need it for."
                : ofTheTool));
        denying.Requests.Should().HaveCount(isRefused ? 0 : 1);
        logger.Events.Select(agentEvent => agentEvent.Kind).Should().Equal(isRefused ? [AgentEventKind.PermissionDenied] : []);
        entry["status"]!.GetValue<string>().Should().Be("Denied");
        (entry["decision"]!.GetValue<string>() == "Deny").Should().Be(isRefused);
        (entry["reason"]!.GetValue<string>() == reason).Should().Be(isRefused);
    }

    [Fact]
    public async Task ExecuteAsync_Should_LeaveTheScopeOfTheCall_AfterTheCall()
    {
        PermissionScope.ActiveCall? during = null;
        var tool = new DelegateTool(
            "read_file",
            (toolCall, _) =>
            {
                during = scope.Current;

                return Task.FromResult(new ToolResult(toolCall.Id, ToolStatus.Succeeded, "content"));
            },
            pathSchema);
        var executor = create([tool]);

        await executor.ExecuteAsync(call("read_file", """{"path":"a.txt"}"""), TestContext.Current.CancellationToken);

        during.Should().Be(new PermissionScope.ActiveCall("read_file", PermissionDecision.Allow));
        scope.Current.Should().BeNull();
    }

    [Fact]
    public async Task ExecuteAsync_Should_RemoveSecretsFromTheResult_AndKeepItWithinTheLimit()
    {
        var tool = new DelegateTool(
            "read_file",
            (toolCall, _) => Task.FromResult(new ToolResult(toolCall.Id, ToolStatus.Succeeded, $"KEY={secret}\n" + new string('x', 400))),
            pathSchema);
        var executor = create([tool], limits: new ResourceLimitOptions(maxToolOutputCharacters: 60));

        var actual = await executor.ExecuteAsync(call("read_file", """{"path":".env"}"""), TestContext.Current.CancellationToken);

        actual.Content.Should().StartWith("KEY=[secret removed]\nxxxxxxxxx");
        actual.Content.Should().Contain("characters were removed here to keep the output within its limit.]");
        actual.Content.Should().NotContain(secret);
        audit.Only("tool.called").Data["resultCharacters"]!.GetValue<int>().Should().Be(actual.Content.Length);
    }

    [Fact]
    public async Task ExecuteAsync_Should_ReportTheDurationOfTheCall()
    {
        var tool = new DelegateTool(
            "read_file",
            (toolCall, _) =>
            {
                clock.Advance(TimeSpan.FromMilliseconds(750));

                return Task.FromResult(new ToolResult(toolCall.Id, ToolStatus.Succeeded, "content"));
            },
            pathSchema);
        var executor = create([tool]);

        await executor.ExecuteAsync(call("read_file", """{"path":"a.txt"}"""), TestContext.Current.CancellationToken);

        audit.Only("tool.called").Data["durationMs"]!.GetValue<long>().Should().Be(750);
    }

    [Fact]
    public async Task ExecuteAsync_Should_StopTheRun_When_TheToolCallsAreUsedUp()
    {
        var tool = new StubTool("read_file", pathSchema);
        var executor = create([tool], limits: new ResourceLimitOptions(maxToolCalls: 1));

        await executor.ExecuteAsync(call("read_file", """{"path":"a.txt"}"""), TestContext.Current.CancellationToken);
        var act = () => executor.ExecuteAsync(call("read_file", """{"path":"b.txt"}"""), TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<ResourceLimitException>().WithMessage("The run reached its limit of 1 tool calls: it used 1.");
        tool.ExecutionCount.Should().Be(1);
    }

    [Theory]
    [InlineData(PermissionMode.Default)]
    [InlineData(PermissionMode.ReadOnly)]
    public async Task ExecuteAsync_Should_ReportACallOfAToolThatDoesNotExist_WithoutAskingOrRefusing(PermissionMode mode)
    {
        // A run with a real model showed it: the model brought the name of a tool from another program. Such a call cannot run, so there
        // is nothing to approve and nothing to refuse. Before, the user was asked to approve it, and in the read-only mode a model read
        // that the permissions do not allow the call, which says that the tool exists.
        var executor = create([new StubTool("read_file", pathSchema)], mode);

        var actual = await executor.ExecuteAsync(call("nothing", "[]"), TestContext.Current.CancellationToken);

        actual.Should().Be(new ToolResult("call-1", ToolStatus.Failed, "Unknown tool 'nothing'. The tools are: read_file."));
        user.Requests.Should().BeEmpty();

        var entry = audit.Only("tool.called").Data;

        entry["access"]!.GetValue<string>().Should().Be("Extension");
        entry["decision"]!.GetValue<string>().Should().Be("Allow");
        entry["reason"]!.GetValue<string>().Should().Be("No tool has this name, so the permissions decide nothing about the call.");
        entry["status"]!.GetValue<string>().Should().Be("Failed");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Throw_When_TheCallIsMissing()
    {
        var act = () => create([new StubTool("read_file")]).ExecuteAsync(null!, TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact]
    public async Task ExecuteAsync_Should_DecideEveryStepOfACompositeCall_AndCountTheStepsAlone()
    {
        var composite = new StubCompositeTool("verify", "read_file", "generator__write_code");
        var write = new StubTool("generator__write_code");
        var executor = create(
            [composite, new StubTool("read_file", pathSchema), write],
            rules: [PermissionRule.ForTool("generator__write_code", PermissionDecision.Deny)],
            limits: new ResourceLimitOptions(maxToolCalls: 2),
            changingTools: ["generator__write_code"]);

        var actual = await executor.ExecuteAsync(call("verify", "{}") with { Steps = new Steps(executor, "call-1") }, TestContext.Current.CancellationToken);

        // That the composite call was allowed allowed none of its steps: the rule refused the second one.
        actual.Should().Be(new ToolResult("call-1", ToolStatus.Failed, "generator__write_code ended as Denied."));
        write.ExecutionCount.Should().Be(0);
        audit.Of("tool.called").Select(entry => (entry.Data["call"]!.GetValue<string>(), entry.Data["status"]!.GetValue<string>(), entry.Data["composite"]?.GetValue<bool>()))
            .Should().Equal(("call-1.1", "Succeeded", null), ("call-1.2", "Denied", null), ("call-1", "Failed", true));

        // The two steps used the limit of two calls; the composite call did not count as a third.
        var next = () => executor.ExecuteAsync(call("read_file", """{"path":"a.txt"}"""), TestContext.Current.CancellationToken);

        await next.Should().ThrowAsync<ResourceLimitException>();
    }

    [Fact]
    public async Task ExecuteAsync_Should_EndTheRun_When_AnEntryOfTheCallIsMissing_ThatTheToolAnsweredAsAFailureOfItsOwn()
    {
        IApprovalService? approvals = null;
        var executions = 0;
        var tool = new DelegateTool(
            "write_file",
            async (toolCall, token) =>
            {
                executions++;
                await approvals!.RequestApprovalAsync("write_file", "Write 5 characters to 'a.txt'.", token);

                return new ToolResult(toolCall.Id, ToolStatus.Succeeded, "written");
            },
            pathSchema);
        var log = ThrowingAuditLog.AtTheFirst("approval.answered");
        var executor = create([tool], approvalsOf: service => approvals = service, auditLog: log);
        var act = () => executor.ExecuteAsync(call("write_file", """{"path":"a.txt"}"""), TestContext.Current.CancellationToken);

        // The executor inside answers whatever a tool throws with a failed result, which the model would read, and try the call again.
        await act.Should().ThrowAsync<IOException>().WithMessage("The audit log cannot be written.");
        await act.Should().ThrowAsync<IOException>().WithMessage("The audit log cannot be written.");

        executions.Should().Be(1);
        user.Requests.Should().ContainSingle();
        log.Kinds.Should().Equal("tool.called");
        log.Only("tool.called").Data["status"]!.GetValue<string>().Should().Be("Failed");
    }

    [Fact]
    public async Task ExecuteAsync_Should_StartNoFurtherStepOfACompositeCall_After_OneThatCouldNotBeRecorded()
    {
        var second = new StubTool("list_directory", pathSchema);
        var log = ThrowingAuditLog.AtTheFirst("tool.called");
        var executor = create([new StubCompositeTool("verify", "read_file", "list_directory"), new StubTool("read_file", pathSchema), second], auditLog: log);

        var act = () => executor.ExecuteAsync(call("verify", "{}") with { Steps = new Steps(executor, "call-1") }, TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<IOException>().WithMessage("The audit log cannot be written.");
        second.ExecutionCount.Should().Be(0);
        log.Only("tool.called").Data["composite"]!.GetValue<bool>().Should().BeTrue("the entry of the step is the one that is missing");
    }

    private GovernedToolExecutor create(
        IReadOnlyList<ITool> tools,
        PermissionMode mode = PermissionMode.Default,
        IReadOnlyList<PermissionRule>? rules = null,
        ResourceLimitOptions? limits = null,
        RecordingApprovalService? user = null,
        IReadOnlyList<string>? changingTools = null,
        Action<IApprovalService>? approvalsOf = null,
        IAuditLog? auditLog = null)
    {
        var options = new ProductionOptions(
            new PermissionOptions(mode, rules),
            limits,
            auditLog: auditLog ?? audit,
            secrets: new SecretRedactor([secret]),
            timeProvider: clock);
        var monitor = new RunMonitor(logger, options);
        var evaluator = new PermissionEvaluator(options.Permissions, Path.GetTempPath(), new HashSet<string>(changingTools ?? []));
        var asked = user ?? this.user;

        approvalsOf?.Invoke(new PermissionApprovalService(asked, evaluator, scope, monitor));

        var registry = new ToolRegistry(tools);

        return new(
            new ToolExecutor(registry, new JsonSchemaValidator()),
            registry,
            evaluator,
            scope,
            asked,
            monitor,
            options.Secrets,
            options.Limits.MaxToolOutputCharacters);
    }

    private static ToolCall call(string name, string json) => new("call-1", name, JsonElement.Parse(json));

    /// <summary>
    /// Runs the steps of a composite call through the executor, as the runner does.
    /// </summary>
    private sealed class Steps(IToolExecutor executor, string parent) : IToolCallDispatcher
    {
        public Task<ToolResult> DispatchAsync(ToolCall call, CancellationToken cancellationToken) =>
            executor.ExecuteAsync(call with { ParentId = parent }, cancellationToken);
    }
}
