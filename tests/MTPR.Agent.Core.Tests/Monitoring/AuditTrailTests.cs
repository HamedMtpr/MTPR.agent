using System.Text.Json.Nodes;
using MTPR.Agent.Core.Abstractions.Auditing;
using MTPR.Agent.Core.Monitoring;
using MTPR.Agent.Core.Security;
using MTPR.Agent.Core.Tests.TestDoubles;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Monitoring;

public sealed class AuditTrailTests : UnitTest
{
    [Fact]
    public void Write_Should_AddTheTimeAndTheRunner_AndRemoveSecretsFromTheTexts()
    {
        var log = new RecordingAuditLog();
        var time = new DateTimeOffset(2026, 12, 9, 8, 30, 0, TimeSpan.Zero);
        var trail = new AuditTrail(log, new SecretRedactor(["sk-live-1234567890"]), new FixedTimeProvider(time), "run-7");

        trail.Write(
            "command.executed",
            new JsonObject
            {
                ["program"] = "curl",
                ["arguments"] = "-H Authorization:sk-live-1234567890 https://example.invalid",
                ["exitCode"] = 0,
                ["timedOut"] = false,
                ["cost"] = (decimal?)null
            });

        var entry = log.Entries.Should().ContainSingle().Subject;

        entry.Time.Should().Be(time);
        entry.Run.Should().Be("run-7");
        entry.Kind.Should().Be("command.executed");
        entry.Data.ToJsonString().Should().Be(
            """{"program":"curl","arguments":"-H Authorization:[secret removed] https://example.invalid","exitCode":0,"timedOut":false,"cost":null}""");
    }

    [Fact]
    public void EnsureComplete_Should_Throw_FromTheFirstEntryOnThatTheLogDidNotTake()
    {
        // This log does not remember what it refused, as a host may write one. The trail remembers it.
        var log = new ThrowingAuditLog(entry => entry.Kind == "command.executed");
        var trail = create(log);

        trail.Write("event.ToolStarted", []);
        trail.Failure.Should().BeNull();
        trail.Invoking(item => item.EnsureComplete()).Should().NotThrow();

        var write = () => trail.Write("command.executed", []);
        var first = write.Should().Throw<IOException>().Which;
        var second = write.Should().Throw<IOException>().Which;

        // What follows is still written: the more the log has, the better it says how far the run came.
        trail.Write("tool.called", []);

        log.Kinds.Should().Equal("event.ToolStarted", "tool.called");
        trail.Failure.Should().BeSameAs(first).And.NotBeSameAs(second);
        trail.Invoking(item => item.EnsureComplete()).Should().Throw<IOException>()
            .WithMessage("The audit log cannot be written.")
            .Which.InnerException.Should().BeSameAs(first);
    }

    [Fact]
    public void Failure_Should_BeTheOneOfTheLog_When_SomebodyElseWroteTheEntryThatIsMissing()
    {
        // The host writes to the log of a run as well, and answers for its own entries. The run looks at the log and not only at what it wrote.
        IOException failure = new("The entry 'session.closed' could not be written to the audit log: The disk is full.");
        var log = Substitute.For<IAuditLog>();
        var trail = create(log);

        trail.Failure.Should().BeNull();
        log.Failure.Returns(failure);

        trail.Failure.Should().BeSameAs(failure);
        trail.Invoking(item => item.EnsureComplete()).Should().Throw<IOException>().WithMessage(failure.Message);
    }

    private static AuditTrail create(IAuditLog log) =>
        new(log, SecretRedactor.None, TimeProvider.System, "run-7");
}
