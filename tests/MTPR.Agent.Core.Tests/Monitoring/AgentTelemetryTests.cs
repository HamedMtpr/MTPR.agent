using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Models.Security;
using MTPR.Agent.Core.Monitoring;
using MTPR.Agent.Core.Tests.TestDoubles;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Monitoring;

public sealed class AgentTelemetryTests : UnitTest
{
    [Fact]
    public void Default_Should_PublishUnderTheNameOfTheAgent()
    {
        AgentTelemetry.Default.Meter.Name.Should().Be("MTPR.Agent");
        AgentTelemetry.MeterName.Should().Be("MTPR.Agent");
    }

    [Fact]
    public void RecordRun_Should_CountTheRunAndMeasureItsDuration()
    {
        using var telemetry = new AgentTelemetry();
        using var metrics = new MetricRecorder(telemetry);

        telemetry.RecordRun(AgentStatus.Succeeded, TimeSpan.FromSeconds(90));

        metrics.Of("mtpr.agent.runs").Should().ContainSingle().Which.Should().BeEquivalentTo(new { Value = 1d, Tags = new Dictionary<string, string> { ["status"] = "Succeeded" } });
        metrics.Of("mtpr.agent.run.duration").Should().ContainSingle().Which.Value.Should().Be(90);
    }

    [Fact]
    public void RecordModelCall_Should_PublishTheCallItsTokensItsCostAndItsDuration()
    {
        using var telemetry = new AgentTelemetry();
        using var metrics = new MetricRecorder(telemetry);

        telemetry.RecordModelCall("gpt-4o-mini", new TokenUsage(1_200, 340), 0.25m, "USD", TimeSpan.FromSeconds(2.5));

        metrics.Of("mtpr.agent.model.calls").Should().ContainSingle().Which.Tags.Should().Equal(new Dictionary<string, string> { ["model"] = "gpt-4o-mini", ["outcome"] = "answered" });
        metrics.Of("mtpr.agent.model.duration").Should().ContainSingle().Which.Value.Should().Be(2.5);
        metrics.Of("mtpr.agent.model.tokens").Select(measurement => (measurement.Value, measurement.Tags["direction"])).Should().Equal((1_200d, "input"), (340d, "output"));
        metrics.Of("mtpr.agent.model.cost").Should().ContainSingle().Which.Should().BeEquivalentTo(new { Value = 0.25d, Tags = new Dictionary<string, string> { ["model"] = "gpt-4o-mini", ["currency"] = "USD" } });
    }

    [Fact]
    public void RecordModelCall_Should_PublishNoCost_When_ThePriceIsNotKnown()
    {
        using var telemetry = new AgentTelemetry();
        using var metrics = new MetricRecorder(telemetry);

        telemetry.RecordModelCall("local", new TokenUsage(1, 1), null, "USD", TimeSpan.Zero);

        metrics.Of("mtpr.agent.model.cost").Should().ContainSingle().Which.Value.Should().Be(0);
    }

    [Fact]
    public void RecordModelFailureAndRetry_Should_PublishThem()
    {
        using var telemetry = new AgentTelemetry();
        using var metrics = new MetricRecorder(telemetry);

        telemetry.RecordModelFailure("gpt-4o-mini", TimeSpan.FromSeconds(30));
        telemetry.RecordModelRetry("gpt-4o-mini");

        metrics.Of("mtpr.agent.model.calls").Should().ContainSingle().Which.Tags["outcome"].Should().Be("failed");
        metrics.Of("mtpr.agent.model.duration").Should().ContainSingle().Which.Value.Should().Be(30);
        metrics.Of("mtpr.agent.model.retries").Should().ContainSingle().Which.Tags["model"].Should().Be("gpt-4o-mini");
    }

    [Fact]
    public void RecordToolCall_Should_PublishTheCallItsDurationAndTheDecision()
    {
        using var telemetry = new AgentTelemetry();
        using var metrics = new MetricRecorder(telemetry);

        telemetry.RecordToolCall("write_file", ToolStatus.Denied, new PermissionEvaluation(PermissionDecision.Deny, ToolAccess.Write, "rule"), TimeSpan.FromMilliseconds(250));

        metrics.Of("mtpr.agent.tool.calls").Should().ContainSingle().Which.Tags.Should().Equal(new Dictionary<string, string> { ["tool"] = "write_file", ["status"] = "Denied" });
        metrics.Of("mtpr.agent.tool.duration").Should().ContainSingle().Which.Value.Should().Be(0.25);
        metrics.Of("mtpr.agent.permission.decisions").Should().ContainSingle().Which.Tags.Should().Equal(new Dictionary<string, string> { ["decision"] = "Deny", ["access"] = "Write" });
    }

    [Theory]
    [InlineData(true, "succeeded")]
    [InlineData(false, "failed")]
    public void RecordCommand_Should_PublishTheCommandAndItsDuration(bool succeeded, string outcome)
    {
        using var telemetry = new AgentTelemetry();
        using var metrics = new MetricRecorder(telemetry);

        telemetry.RecordCommand("dotnet", succeeded, TimeSpan.FromSeconds(12));

        metrics.Of("mtpr.agent.commands").Should().ContainSingle().Which.Tags.Should().Equal(new Dictionary<string, string> { ["program"] = "dotnet", ["outcome"] = outcome });
        metrics.Of("mtpr.agent.command.duration").Should().ContainSingle().Which.Value.Should().Be(12);
    }

    [Fact]
    public void Dispose_Should_StopTheInstruments()
    {
        var telemetry = new AgentTelemetry();
        using var metrics = new MetricRecorder(telemetry);

        telemetry.Dispose();
        telemetry.RecordModelRetry("m");

        metrics.Measurements.Should().BeEmpty();
    }
}
