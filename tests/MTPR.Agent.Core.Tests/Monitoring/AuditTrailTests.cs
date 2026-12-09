using System.Text.Json.Nodes;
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
}
