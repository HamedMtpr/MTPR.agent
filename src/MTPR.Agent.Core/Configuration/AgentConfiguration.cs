using MTPR.Agent.Core.Abstractions.Auditing;
using MTPR.Agent.Core.Models.Security;
using MTPR.Agent.Core.Monitoring;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Paths;
using MTPR.Agent.Core.Security;

namespace MTPR.Agent.Core.Configuration;

/// <summary>
/// The settings of the agent as they were read from configuration files and from the environment, checked and ready to use.
/// The options for a workspace are created only from files that lie outside of that workspace.
/// </summary>
public sealed class AgentConfiguration
{
    private readonly SandboxSettings sandbox;
    private readonly byte[]? auditKey;
    private readonly string description;

    internal AgentConfiguration(
        AgentOptions agent,
        PermissionOptions permissions,
        SandboxSettings sandbox,
        ResourceLimitOptions limits,
        RetryOptions retry,
        PricingOptions pricing,
        string? auditDirectory,
        byte[]? auditKey,
        SecretRedactor secrets,
        IReadOnlyList<string> sources,
        string description)
    {
        Agent = agent;
        Permissions = permissions;
        this.sandbox = sandbox;
        Limits = limits;
        Retry = retry;
        Pricing = pricing;
        AuditDirectory = auditDirectory;
        this.auditKey = auditKey;
        Secrets = secrets;
        Sources = sources;
        this.description = description;
    }

    /// <summary>
    /// Gets the model and the limits of the agent loop.
    /// </summary>
    public AgentOptions Agent { get; }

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
    /// Gets the absolute directory of the audit logs, or <see langword="null"/> when none is configured.
    /// </summary>
    public string? AuditDirectory { get; }

    /// <summary>
    /// Gets the values of the environment variables whose names the configuration treats as the names of secrets.
    /// </summary>
    public SecretRedactor Secrets { get; }

    /// <summary>
    /// Gets what the settings were read from, in the order in which a later source replaced the settings of an earlier one.
    /// </summary>
    public IReadOnlyList<string> Sources { get; }

    /// <summary>
    /// Gets why no run starts with these settings, although each one of them can be used: they limit the cost, and nobody gave the price of the model.
    /// <see langword="null"/> when they do not limit the cost, or when the price is known.
    /// </summary>
    public string? CostLimitProblem => Limits.CostProblem(Pricing, Agent.Model);

    /// <summary>
    /// Gets the secret that the audit log calculates its hashes with, read from the environment variable that the configuration names.
    /// </summary>
    /// <returns>The key, or <see langword="null"/> when the configuration names no variable.</returns>
    public byte[]? GetAuditKey() => auditKey?.ToArray();

    /// <summary>
    /// Creates the conditions under which the commands of the agent start in a workspace.
    /// </summary>
    /// <param name="workspaceRoot">The workspace root.</param>
    /// <returns>The sandbox options for a command runner.</returns>
    /// <exception cref="ArgumentException">A configuration file lies inside the workspace.</exception>
    public SandboxOptions CreateSandboxOptions(string workspaceRoot)
    {
        ensureOutside(workspaceRoot);

        return new(
            workspaceRoot,
            sandbox.AllowedExecutables,
            sandbox.InheritedVariables,
            sandbox.Variables,
            sandbox.Timeout,
            sandbox.MaxOutputCharacters ?? SandboxOptions.DefaultMaxOutputCharacters,
            sandbox.Launcher);
    }

    /// <summary>
    /// Creates the production options for the runner factory of an agent that works in a workspace.
    /// </summary>
    /// <param name="workspaceRoot">The workspace root.</param>
    /// <param name="auditLog">The log that records what the agent does; nothing is recorded when omitted.</param>
    /// <param name="telemetry">The instruments for the measurements; the shared ones when omitted.</param>
    /// <param name="timeProvider">The clock; the system clock when omitted.</param>
    /// <returns>The permissions, the limits, the retries, the prices and the secrets of the configuration, with the given log and instruments.</returns>
    /// <exception cref="ArgumentException">A configuration file lies inside the workspace.</exception>
    public ProductionOptions CreateProductionOptions(
        string workspaceRoot,
        IAuditLog? auditLog = null,
        AgentTelemetry? telemetry = null,
        TimeProvider? timeProvider = null)
    {
        ensureOutside(workspaceRoot);

        return new(Permissions, Limits, Retry, Pricing, auditLog, Secrets, telemetry, timeProvider);
    }

    /// <summary>
    /// Shows the settings as they are in effect, after every source was applied. Secrets are not part of the settings.
    /// </summary>
    /// <returns>The settings as indented JSON.</returns>
    public string Describe() => description;

    // A file inside the workspace belongs to the repository, and the tools of the agent can write it. Either of them would decide what the agent may do.
    private void ensureOutside(string workspaceRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workspaceRoot);

        if (Sources.Where(Path.IsPathFullyQualified).FirstOrDefault(file => RepositoryPath.IsInside(workspaceRoot, file)) is { } inside)
        {
            throw new ArgumentException(
                $"The configuration file '{inside}' lies inside the workspace. The configuration must lie outside of it, where neither the repository nor the agent can change what the agent may do.",
                nameof(workspaceRoot));
        }
    }

    /// <summary>
    /// The settings of the sandbox, which become options once the workspace is known.
    /// </summary>
    internal sealed record SandboxSettings(
        IReadOnlyList<string>? AllowedExecutables,
        IReadOnlyList<string>? InheritedVariables,
        IReadOnlyDictionary<string, string>? Variables,
        TimeSpan? Timeout,
        int? MaxOutputCharacters,
        SandboxLauncher? Launcher);
}
