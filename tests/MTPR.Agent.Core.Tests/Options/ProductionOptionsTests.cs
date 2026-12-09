using MTPR.Agent.Core.Auditing;
using MTPR.Agent.Core.Models.Monitoring;
using MTPR.Agent.Core.Models.Security;
using MTPR.Agent.Core.Monitoring;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Security;
using MTPR.Agent.Core.Tests.TestDoubles;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Options;

public sealed class ProductionOptionsTests : UnitTest
{
    [Fact]
    public void Constructor_Should_KeepTheAgentAsItIs_When_NothingIsGiven()
    {
        var actual = new ProductionOptions();

        actual.Permissions.Mode.Should().Be(PermissionMode.Default);
        actual.Permissions.Rules.Should().BeEmpty();
        actual.Limits.Should().BeSameAs(ResourceLimitOptions.None);
        actual.Retry.MaxAttempts.Should().Be(RetryOptions.DefaultMaxAttempts);
        actual.Pricing.Should().BeSameAs(PricingOptions.None);
        actual.AuditLog.Should().BeSameAs(NullAuditLog.Instance);
        actual.Secrets.Should().BeSameAs(SecretRedactor.None);
        actual.Telemetry.Should().BeSameAs(AgentTelemetry.Default);
        actual.TimeProvider.Should().BeSameAs(TimeProvider.System);
    }

    [Fact]
    public void Constructor_Should_KeepWhatIsGiven()
    {
        var permissions = new PermissionOptions(PermissionMode.ReadOnly);
        var limits = new ResourceLimitOptions(maxToolCalls: 10);
        var retry = new RetryOptions(2);
        var pricing = new PricingOptions(new Dictionary<string, ModelPrice> { ["m"] = new(1m, 2m) });
        var auditLog = new RecordingAuditLog();
        var secrets = new SecretRedactor(["a-secret-value"]);
        using var telemetry = new AgentTelemetry();
        var clock = new FixedTimeProvider(DateTimeOffset.UnixEpoch);

        var actual = new ProductionOptions(permissions, limits, retry, pricing, auditLog, secrets, telemetry, clock);

        actual.Permissions.Should().BeSameAs(permissions);
        actual.Limits.Should().BeSameAs(limits);
        actual.Retry.Should().BeSameAs(retry);
        actual.Pricing.Should().BeSameAs(pricing);
        actual.AuditLog.Should().BeSameAs(auditLog);
        actual.Secrets.Should().BeSameAs(secrets);
        actual.Telemetry.Should().BeSameAs(telemetry);
        actual.TimeProvider.Should().BeSameAs(clock);
    }
}
