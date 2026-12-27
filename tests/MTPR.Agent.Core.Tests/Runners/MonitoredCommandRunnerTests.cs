using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Monitoring;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Runners;
using MTPR.Agent.Core.Tests.TestDoubles;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Runners;

public sealed class MonitoredCommandRunnerTests : UnitTest
{
    private readonly RecordingAuditLog audit = new();
    private readonly FixedTimeProvider clock = new(new DateTimeOffset(2026, 12, 9, 8, 0, 0, TimeSpan.Zero));
    private readonly RunMonitor monitor;

    public MonitoredCommandRunnerTests()
    {
        monitor = new(new SpyAgentLogger(), new ProductionOptions(auditLog: audit, timeProvider: clock));
    }

    [Fact]
    public async Task RunAsync_Should_ReturnTheResult_AndReportTheCommand()
    {
        var inner = new ScriptedCommandRunner(_ =>
        {
            clock.Advance(TimeSpan.FromSeconds(4));

            return new CommandResult(1, "error CS1002");
        });
        var runner = new MonitoredCommandRunner(inner, monitor);

        var actual = await runner.RunAsync("dotnet", ["build", "--nologo"], "/work/space", TestContext.Current.CancellationToken);

        actual.Should().Be(new CommandResult(1, "error CS1002"));
        inner.Commands.Should().Equal("dotnet build --nologo");
        audit.Only("command.executed").Data.ToJsonString().Should().Be(
            """{"program":"dotnet","arguments":"build --nologo","workingDirectory":"/work/space","exitCode":1,"durationMs":4000}""");
        var report = monitor.Complete(new(AgentStatus.Succeeded, "Done."));

        report.Commands.Should().Be(1);
        report.CommandDuration.Should().Be(TimeSpan.FromSeconds(4));
    }

    [Fact]
    public async Task RunAsync_Should_ReportACommandThatWasNotAllowed_WithoutAnExitCode()
    {
        var inner = new ScriptedCommandRunner(_ => throw new PolicyViolationException("The sandbox does not allow the program 'curl'."));
        var runner = new MonitoredCommandRunner(inner, monitor);

        var act = () => runner.RunAsync("curl", ["https://example.invalid"], "/work/space", TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<PolicyViolationException>();
        audit.Only("command.executed").Data.ToJsonString().Should().Be(
            """{"program":"curl","arguments":"https://example.invalid","workingDirectory":"/work/space","exitCode":null,"durationMs":0}""");
    }

    [Fact]
    public async Task RunAsync_Should_StartNoCommand_AfterOneThatCouldNotBeRecorded()
    {
        var inner = new ScriptedCommandRunner(_ => new CommandResult(0, "ok"));
        var log = ThrowingAuditLog.AtTheFirst("command.executed");
        var runner = new MonitoredCommandRunner(inner, new(new SpyAgentLogger(), new ProductionOptions(auditLog: log, timeProvider: clock)));

        var first = () => runner.RunAsync("git", ["fetch"], "/work/space", TestContext.Current.CancellationToken);
        var second = () => runner.RunAsync("git", ["status"], "/work/space", TestContext.Current.CancellationToken);

        // The first command ran and is missing in the log. The log would take the entry of the second one, which would look like the first command.
        await first.Should().ThrowAsync<IOException>().WithMessage("The audit log cannot be written.");
        await second.Should().ThrowAsync<IOException>().WithMessage("The audit log cannot be written.");
        inner.Commands.Should().Equal("git fetch");
        log.Kinds.Should().BeEmpty();
    }
}
