using System.Text.Json;
using MTPR.Agent.Core.Abstractions.Auditing;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Models.Monitoring;
using MTPR.Agent.Core.Models.Security;
using MTPR.Agent.Core.Monitoring;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Security;
using MTPR.Agent.Core.Tests.TestDoubles;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Monitoring;

public sealed class RunMonitorTests : UnitTest, IDisposable
{
    private const string secret = "sk-live-1234567890";

    private readonly SpyAgentLogger logger = new();
    private readonly RecordingAuditLog audit = new();
    private readonly AgentTelemetry telemetry = new();
    private readonly FixedTimeProvider clock = new(new DateTimeOffset(2026, 12, 9, 8, 0, 0, TimeSpan.Zero));
    private readonly MetricRecorder metrics;
    private readonly RunMonitor monitor;

    public RunMonitorTests()
    {
        metrics = new(telemetry);
        monitor = create();
    }

    public void Dispose()
    {
        metrics.Dispose();
        telemetry.Dispose();
    }

    [Fact]
    public void Log_Should_PassTheEventOnWithoutSecrets_AndAuditIt()
    {
        monitor.Log(new(AgentEventKind.ToolCompleted, 3, $"run_command: printed {secret}"));

        logger.Events.Should().Equal(new AgentEvent(AgentEventKind.ToolCompleted, 3, "run_command: printed [secret removed]") { Counts = new(0, 0, 0, 0) });
        var entry = audit.Only("event.ToolCompleted");

        entry.Run.Should().Be(monitor.Run);
        entry.Time.Should().Be(clock.Now);
        entry.Data.ToJsonString().Should().Be("""{"iteration":3,"message":"run_command: printed [secret removed]"}""");
    }

    [Fact]
    public void Log_Should_PassTheCallOfAnEventOnWithoutSecrets_AndKeepItOutOfTheAuditLog()
    {
        var call = new ToolCallReport("call-1-1", "run_command", JsonElement.Parse($$"""{"command":"echo {{secret}}"}""")) { Status = ToolStatus.Succeeded, Result = secret };

        monitor.Log(new(AgentEventKind.ToolCompleted, 1, "run_command (call-1-1): Succeeded") { Call = call });

        var logged = logger.Events.Should().ContainSingle().Which.Call!;
        logged.Arguments.GetRawText().Should().Be("""{"command":"echo [secret removed]"}""");
        logged.Result.Should().Be("[secret removed]");

        // The audit log has an entry of its own for every call.
        audit.Only("event.ToolCompleted").Data.ToJsonString().Should().Be("""{"iteration":1,"message":"run_command (call-1-1): Succeeded"}""");
    }

    [Fact]
    public void Log_Should_ShortenALongMessageInTheAuditLog_AndKeepItInTheExecutionLog()
    {
        var message = new string('m', 5_000);

        monitor.Log(new(AgentEventKind.Warning, 1, message));

        logger.Events.Should().ContainSingle().Which.Message.Should().Be(message);
        audit.Only("event.Warning").Data["message"]!.GetValue<string>().Should().HaveLength(2_006).And.EndWith(" [...]");
    }

    [Fact]
    public void Log_Should_TellTheCountsOfTheMoment_AsTheReportCountsThem()
    {
        var evaluation = new PermissionEvaluation(PermissionDecision.Allow, ToolAccess.Execute, "rule");

        monitor.Log(new(AgentEventKind.RunStarted, 0, "task"));
        monitor.ModelCalled("priced", new TokenUsage(1, 1), estimated: false, TimeSpan.Zero);
        monitor.Log(new(AgentEventKind.ModelResponded, 1, "Finish reason: ToolCalls"));

        // The two steps of a composite call count, one of them as denied. The composite call has the same events, and does not count.
        monitor.ToolCalled(new ToolCall("call-1-1.1", "build_project", JsonElement.Parse("{}")) { ParentId = "call-1-1" }, evaluation, new("call-1-1.1", ToolStatus.Succeeded, "ok"), TimeSpan.Zero);
        monitor.Log(new(AgentEventKind.ToolCompleted, 1, "build_project (call-1-1.1): Succeeded"));
        monitor.ToolCalled(new ToolCall("call-1-1.2", "run_tests", JsonElement.Parse("{}")) { ParentId = "call-1-1" }, evaluation, new("call-1-1.2", ToolStatus.Denied, "x"), TimeSpan.Zero);
        monitor.Log(new(AgentEventKind.ToolCompleted, 1, "run_tests (call-1-1.2): Denied"));
        monitor.ToolCalled(new ToolCall("call-1-1", "verify_change", JsonElement.Parse("{}")), evaluation, new("call-1-1", ToolStatus.Failed, "Not verified."), TimeSpan.Zero, composite: true);
        monitor.Log(new(AgentEventKind.ToolCompleted, 1, "verify_change (call-1-1): Failed"));

        logger.Events.Select(agentEvent => agentEvent.Counts).Should().Equal(
            new RunCounts(ModelCalls: 0, ModelRetries: 0, ToolCalls: 0, DeniedCalls: 0),
            new RunCounts(ModelCalls: 1, ModelRetries: 0, ToolCalls: 0, DeniedCalls: 0),
            new RunCounts(ModelCalls: 1, ModelRetries: 0, ToolCalls: 1, DeniedCalls: 0),
            new RunCounts(ModelCalls: 1, ModelRetries: 0, ToolCalls: 2, DeniedCalls: 1),
            new RunCounts(ModelCalls: 1, ModelRetries: 0, ToolCalls: 2, DeniedCalls: 1));
        monitor.Complete(new(AgentStatus.Failed, "Failed.")).Should().Match<RunReport>(report => report.ModelCalls == 1 && report.ToolCalls == 2);

        // The audit log has an entry for every call, and needs no counts.
        audit.Entries.Where(entry => entry.Kind.StartsWith("event.", StringComparison.Ordinal)).Should().OnlyContain(entry => entry.Data.Count == 2);
    }

    [Fact]
    public void Report_Should_AddAnEventOfTheIterationThatIsRunning()
    {
        monitor.Report(AgentEventKind.PermissionDenied, "before the first iteration");
        monitor.Log(new(AgentEventKind.ModelRequested, 4, "2 messages"));
        monitor.Report(AgentEventKind.PermissionDenied, "during the fourth iteration");

        logger.Events.Select(agentEvent => (agentEvent.Kind, agentEvent.Iteration)).Should().Equal(
            (AgentEventKind.PermissionDenied, 0),
            (AgentEventKind.ModelRequested, 4),
            (AgentEventKind.PermissionDenied, 4));
    }

    [Fact]
    public void ModelCalled_Should_CountTheCall_AndAuditAndMeasureIt()
    {
        monitor.ModelCalled("priced", new TokenUsage(1_000_000, 500_000), estimated: false, TimeSpan.FromMilliseconds(1_500));

        audit.Only("model.called").Data.ToJsonString().Should().Be(
            """{"model":"priced","promptTokens":1000000,"completionTokens":500000,"estimated":false,"cost":2,"currency":"EUR","durationMs":1500}""");
        metrics.Of("mtpr.agent.model.cost").Should().ContainSingle().Which.Should().BeEquivalentTo(new { Value = 2d, Tags = new Dictionary<string, string> { ["model"] = "priced", ["currency"] = "EUR" } });
        monitor.Complete(new(AgentStatus.Succeeded, "Done.", 1)).Models.Should().Equal(new ModelUsage("priced", 1, 1_000_000, 500_000, false, 2m));
    }

    [Fact]
    public void ModelCalled_Should_AuditNoCost_When_TheModelHasNoPrice()
    {
        monitor.ModelCalled("local", new TokenUsage(10, 5), estimated: true, TimeSpan.Zero);

        audit.Only("model.called").Data.ToJsonString().Should().Be(
            """{"model":"local","promptTokens":10,"completionTokens":5,"estimated":true,"cost":null,"currency":"EUR","durationMs":0}""");
    }

    [Fact]
    public void ModelFailed_Should_AuditAndMeasureTheFailure_WithoutSecrets()
    {
        monitor.ModelFailed("priced", $"The key {secret} was rejected.", TimeSpan.FromSeconds(2));

        audit.Only("model.failed").Data.ToJsonString().Should().Be(
            """{"model":"priced","error":"The key [secret removed] was rejected.","durationMs":2000}""");
        metrics.Of("mtpr.agent.model.calls").Should().ContainSingle().Which.Tags["outcome"].Should().Be("failed");
        monitor.Complete(new(AgentStatus.Failed, "Failed.")).ModelDuration.Should().Be(TimeSpan.FromSeconds(2));
    }

    [Fact]
    public void ModelRetried_Should_CountTheRetry_AndLogIt()
    {
        monitor.Log(new(AgentEventKind.ModelRequested, 2, "3 messages"));

        monitor.ModelRetried("priced", 1, TimeSpan.FromSeconds(1.5), "GapGPT request failed with status 503.");

        logger.Events[^1].Should().Be(new AgentEvent(
            AgentEventKind.ModelRetried,
            2,
            "Attempt 1 of the model call failed: GapGPT request failed with status 503. The call is tried again in 1.5 seconds.")
        {
            Counts = new(ModelCalls: 0, ModelRetries: 1, ToolCalls: 0, DeniedCalls: 0),
        });
        audit.Kinds.Should().Contain("event.ModelRetried");
        metrics.Of("mtpr.agent.model.retries").Should().ContainSingle();
        monitor.Complete(new(AgentStatus.Succeeded, "Done.")).ModelRetries.Should().Be(1);
    }

    [Fact]
    public void ToolCalled_Should_CountTheCall_AndAuditAndMeasureIt()
    {
        var call = new ToolCall("call-3", "run_command", JsonElement.Parse($$"""{"command":"echo {{secret}}"}"""));
        var evaluation = new PermissionEvaluation(PermissionDecision.Ask, ToolAccess.Execute, "The mode decides.");

        monitor.ToolCalled(call, evaluation, new("call-3", ToolStatus.Failed, "Exit code: 1"), TimeSpan.FromMilliseconds(40));

        audit.Only("tool.called").Data.ToJsonString().Should().Be(
            """{"call":"call-3","tool":"run_command","arguments":"{\u0022command\u0022:\u0022echo [secret removed]\u0022}","access":"Execute","decision":"Ask","reason":"The mode decides.","status":"Failed","resultCharacters":12,"durationMs":40}""");
        metrics.Of("mtpr.agent.tool.calls").Should().ContainSingle().Which.Tags.Should().Equal(new Dictionary<string, string> { ["tool"] = "run_command", ["status"] = "Failed" });
        monitor.Complete(new(AgentStatus.Failed, "Failed.")).Tools.Should().Equal(new ToolUsage("run_command", 1, 1, TimeSpan.FromMilliseconds(40), TimeSpan.FromMilliseconds(40)));
    }

    [Fact]
    public void ToolCalled_Should_RecordACompositeCallAndItsSteps_AsParentAndChildren_AndCountEveryStepOnce()
    {
        var limited = create(new ResourceLimitOptions(maxToolCalls: 2));
        var evaluation = new PermissionEvaluation(PermissionDecision.Allow, ToolAccess.Execute, "rule");

        limited.ToolCalled(new ToolCall("call-2-1.1", "build_project", JsonElement.Parse("{}")) { ParentId = "call-2-1" }, evaluation, new("call-2-1.1", ToolStatus.Succeeded, "ok"), TimeSpan.FromSeconds(3));
        limited.ToolCalled(new ToolCall("call-2-1.2", "run_tests", JsonElement.Parse("{}")) { ParentId = "call-2-1" }, evaluation, new("call-2-1.2", ToolStatus.Failed, "x"), TimeSpan.FromSeconds(4));
        limited.ToolCalled(new ToolCall("call-2-1", "verify_change", JsonElement.Parse("{}")), evaluation, new("call-2-1", ToolStatus.Failed, "Not verified."), TimeSpan.FromSeconds(7), composite: true);

        // The log tells the composite call from its steps; the limit, the time and the measures count the steps alone.
        var calls = audit.Entries.Where(entry => entry.Kind == "tool.called").Select(entry => entry.Data).ToList();

        calls.Select(data => (data["call"]!.GetValue<string>(), data["parent"]?.GetValue<string>(), data["composite"]?.GetValue<bool>())).Should().Equal(
            ("call-2-1.1", "call-2-1", null), ("call-2-1.2", "call-2-1", null), ("call-2-1", null, true));
        limited.Complete(new(AgentStatus.Failed, "Failed.")).Should().Match<RunReport>(report => report.ToolCalls == 2 && report.ToolDuration == TimeSpan.FromSeconds(7));
        metrics.Of("mtpr.agent.tool.calls").Select(measure => measure.Tags["tool"]).Should().Equal("build_project", "run_tests");
        limited.Invoking(monitor => monitor.EnsureToolCallAllowed()).Should().Throw<ResourceLimitException>("the two steps used the limit, and the composite call is not a third call");
    }

    [Theory]
    [InlineData(PermissionDecision.Ask, true, "user")]
    [InlineData(PermissionDecision.Ask, false, "user")]
    [InlineData(PermissionDecision.Allow, true, "permissions")]
    [InlineData(PermissionDecision.Deny, false, "permissions")]
    public void ApprovalAnswered_Should_AuditWhoDecided(PermissionDecision decision, bool approved, string decidedBy)
    {
        monitor.ApprovalAnswered("write_file", $"Write 10 characters to 'a.txt' with {secret}.", decision, approved);

        var data = audit.Only("approval.answered").Data;

        data["action"]!.GetValue<string>().Should().Be("write_file");
        data["details"]!.GetValue<string>().Should().Be("Write 10 characters to 'a.txt' with [secret removed].");
        data["decidedBy"]!.GetValue<string>().Should().Be(decidedBy);
        data["approved"]!.GetValue<bool>().Should().Be(approved);
    }

    [Theory]
    [InlineData(0, "succeeded")]
    [InlineData(1, "failed")]
    [InlineData(null, "failed")]
    public void CommandExecuted_Should_CountTheCommand_AndAuditAndMeasureIt(int? exitCode, string outcome)
    {
        monitor.CommandExecuted("git", ["commit", "-m", $"use {secret}"], "/work/space", exitCode, TimeSpan.FromSeconds(1));

        var data = audit.Only("command.executed").Data;

        data["program"]!.GetValue<string>().Should().Be("git");
        data["arguments"]!.GetValue<string>().Should().Be("commit -m use [secret removed]");
        data["workingDirectory"]!.GetValue<string>().Should().Be("/work/space");
        data["exitCode"]?.GetValue<int>().Should().Be(exitCode);
        data["durationMs"]!.GetValue<long>().Should().Be(1_000);
        metrics.Of("mtpr.agent.commands").Should().ContainSingle().Which.Tags["outcome"].Should().Be(outcome);
        monitor.Complete(new(AgentStatus.Succeeded, "Done.")).Commands.Should().Be(1);
    }

    [Fact]
    public void Complete_Should_ReportWhatTheRunnerUsed_AndAuditAndMeasureTheRun()
    {
        monitor.EnsureModelCallAllowed();
        monitor.ModelCalled("priced", new TokenUsage(1_000_000, 0), estimated: false, TimeSpan.FromSeconds(2));
        clock.Advance(TimeSpan.FromSeconds(5));

        var report = monitor.Complete(new(AgentStatus.IterationLimitReached, $"Stopped; the key was {secret}.", 7));

        report.Duration.Should().Be(TimeSpan.FromSeconds(5));
        report.Cost.Should().Be(1m);
        audit.Only("run.completed").Data.ToJsonString().Should().Be(
            """{"status":"IterationLimitReached","summary":"Stopped; the key was [secret removed].","iterations":7,"modelCalls":1,"modelRetries":0,"promptTokens":1000000,"completionTokens":0,"cost":1,"currency":"EUR","toolCalls":0,"commands":0,"durationMs":5000}""");
        metrics.Of("mtpr.agent.runs").Should().ContainSingle().Which.Tags["status"].Should().Be("IterationLimitReached");
        metrics.Of("mtpr.agent.run.duration").Should().ContainSingle().Which.Value.Should().Be(5);
    }

    [Fact]
    public void Ensure_Should_Throw_When_ALimitIsUsedUp()
    {
        var limited = create(new ResourceLimitOptions(maxModelCalls: 1, maxToolCalls: 1));
        var evaluation = new PermissionEvaluation(PermissionDecision.Allow, ToolAccess.Read, "rule");

        limited.ModelCalled("priced", new TokenUsage(1, 1), estimated: false, TimeSpan.Zero);
        limited.ToolCalled(new("c", "read_file", JsonElement.Parse("{}")), evaluation, new("c", ToolStatus.Succeeded, "x"), TimeSpan.Zero);

        var model = limited.EnsureModelCallAllowed;
        var tool = limited.EnsureToolCallAllowed;

        model.Should().Throw<ResourceLimitException>().Which.Limit.Should().Be("model calls");
        tool.Should().Throw<ResourceLimitException>().Which.Limit.Should().Be("tool calls");
    }

    [Fact]
    public void Ensure_Should_Throw_When_AnEntryIsMissingInTheAuditLog_AndTheEndOfTheRunIsStillWritten()
    {
        var log = ThrowingAuditLog.AtTheFirst("command.executed");
        var watched = create(auditLog: log);
        Action<RunMonitor>[] checks = [item => item.EnsureAudited(), item => item.EnsureModelCallAllowed(), item => item.EnsureToolCallAllowed()];

        watched.AuditFailure.Should().BeNull();
        checks.Should().AllSatisfy(check => watched.Invoking(check).Should().NotThrow());

        var command = () => watched.CommandExecuted("git", ["status"], "/work/space", 0, TimeSpan.Zero);
        var refused = command.Should().Throw<IOException>().Which;

        watched.AuditFailure.Should().BeSameAs(refused);
        checks.Should().AllSatisfy(check => watched.Invoking(check).Should().Throw<IOException>().WithMessage("The audit log cannot be written."));

        watched.Complete(new(AgentStatus.Failed, "The audit log cannot be written."));
        log.Kinds.Should().Equal("run.completed");
    }

    [Fact]
    public void Monitors_Should_HaveIdentifiersOfTheirOwn_AndTheClockOfTheOptions()
    {
        var other = create();

        other.Run.Should().NotBe(monitor.Run).And.MatchRegex("^[0-9a-f]{32}$");
        monitor.TimeProvider.Should().BeSameAs(clock);
    }

    private RunMonitor create(ResourceLimitOptions? limits = null, IAuditLog? auditLog = null) =>
        new(
            logger,
            new ProductionOptions(
                limits: limits,
                pricing: new(new Dictionary<string, ModelPrice> { ["priced"] = new(1m, 2m) }, "EUR"),
                auditLog: auditLog ?? audit,
                secrets: new SecretRedactor([secret]),
                telemetry: telemetry,
                timeProvider: clock));
}
