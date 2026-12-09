using MTPR.Agent.Core.Abstractions.Auditing;
using MTPR.Agent.Core.Auditing;
using MTPR.Agent.Core.Monitoring;
using MTPR.Agent.Core.Security;

namespace MTPR.Agent.Core.Options;

/// <summary>
/// What an agent needs when it works for real: what it may do, what it may use, how it recovers from failed model calls,
/// what its tokens cost, where its actions are recorded, how it is measured, and which secrets must not leave it.
/// A host passes the options to the runner factory; everything that is omitted keeps the agent as it is without the options.
/// </summary>
public sealed class ProductionOptions
{
    /// <summary>
    /// Gets what the agent may do without asking, what it has to ask for, and what it may not do.
    /// </summary>
    public PermissionOptions Permissions { get; }

    /// <summary>
    /// Gets what a runner may use.
    /// </summary>
    public ResourceLimitOptions Limits { get; }

    /// <summary>
    /// Gets how a model call that failed for a passing reason is tried again.
    /// </summary>
    public RetryOptions Retry { get; }

    /// <summary>
    /// Gets the prices of the models.
    /// </summary>
    public PricingOptions Pricing { get; }

    /// <summary>
    /// Gets the log that records what the agent does.
    /// </summary>
    public IAuditLog AuditLog { get; }

    /// <summary>
    /// Gets the secrets that are removed from tool results, from the execution log and from the audit log.
    /// </summary>
    public SecretRedactor Secrets { get; }

    /// <summary>
    /// Gets the instruments that publish the measurements of the agent.
    /// </summary>
    public AgentTelemetry Telemetry { get; }

    /// <summary>
    /// Gets the clock that measures durations and dates the audit entries.
    /// </summary>
    public TimeProvider TimeProvider { get; }

    /// <summary>
    /// Initializes the options.
    /// </summary>
    /// <param name="permissions">The permissions; the default mode without rules when omitted, in which every change asks the user as before.</param>
    /// <param name="limits">The resource limits; none when omitted.</param>
    /// <param name="retry">How failed model calls are tried again; the default attempts and waits when omitted.</param>
    /// <param name="pricing">The prices of the models; none when omitted, so that the cost of a run is not known.</param>
    /// <param name="auditLog">The log that records what the agent does; nothing is recorded when omitted.</param>
    /// <param name="secrets">The secrets that must not leave the agent; none when omitted.</param>
    /// <param name="telemetry">The instruments for the measurements; <see cref="AgentTelemetry.Default"/> when omitted.</param>
    /// <param name="timeProvider">The clock; the system clock when omitted.</param>
    public ProductionOptions(
        PermissionOptions? permissions = null,
        ResourceLimitOptions? limits = null,
        RetryOptions? retry = null,
        PricingOptions? pricing = null,
        IAuditLog? auditLog = null,
        SecretRedactor? secrets = null,
        AgentTelemetry? telemetry = null,
        TimeProvider? timeProvider = null)
    {
        Permissions = permissions ?? new();
        Limits = limits ?? ResourceLimitOptions.None;
        Retry = retry ?? new();
        Pricing = pricing ?? PricingOptions.None;
        AuditLog = auditLog ?? NullAuditLog.Instance;
        Secrets = secrets ?? SecretRedactor.None;
        Telemetry = telemetry ?? AgentTelemetry.Default;
        TimeProvider = timeProvider ?? TimeProvider.System;
    }
}
