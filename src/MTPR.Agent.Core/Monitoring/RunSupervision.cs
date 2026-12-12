using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Agents;
using MTPR.Agent.Core.Abstractions.Coding;
using MTPR.Agent.Core.Abstractions.Extensions;
using MTPR.Agent.Core.Auditing;
using MTPR.Agent.Core.Executors;
using MTPR.Agent.Core.Models.Security;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Paths;
using MTPR.Agent.Core.Policies;
using MTPR.Agent.Core.Resilience;
using MTPR.Agent.Core.Runners;
using MTPR.Agent.Core.Security;

namespace MTPR.Agent.Core.Monitoring;

/// <summary>
/// Puts the production options to work for one runner: it creates the monitor and the permissions of the runner,
/// and places them around the parts that the host passed, so that no model call, tool call, command or approval gets past them.
/// </summary>
internal sealed class RunSupervision
{
    private readonly ProductionOptions options;
    private readonly PermissionEvaluator evaluator;
    private readonly PermissionScope scope = new();
    private readonly IApprovalService user;

    private RunSupervision(ProductionOptions options, RunMonitor monitor, PermissionEvaluator evaluator, IApprovalService user)
    {
        this.options = options;
        this.evaluator = evaluator;
        this.user = user;
        Monitor = monitor;
        ApprovalService = new PermissionApprovalService(user, evaluator, scope, monitor);
    }

    /// <summary>
    /// Gets the monitor of the runner. It is also the execution log that the runner writes to.
    /// </summary>
    public RunMonitor Monitor { get; }

    /// <summary>
    /// Gets the approval service that answers from the permissions and asks the user only when they say so.
    /// </summary>
    public IApprovalService ApprovalService { get; }

    /// <summary>
    /// Gets whether the permissions are read-only: the agent reads, and whatever else it does needs a rule that allows it.
    /// </summary>
    public bool ReadsOnly => options.Permissions.Mode == PermissionMode.ReadOnly;

    /// <exception cref="ArgumentException">
    /// A cost limit is set without a price for the model of the run, or the audit log lies inside the workspace.
    /// </exception>
    public static RunSupervision Start(
        ProductionOptions options,
        string workspaceRoot,
        IApprovalService approvalService,
        IAgentLogger logger,
        AgentOptions agentOptions,
        IExtensionCatalog? extensions)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workspaceRoot);

        if (options.Limits.MaxCost is not null && options.Pricing.Find(agentOptions.Model) is null)
        {
            throw new ArgumentException(
                $"A cost limit needs the price of the model '{agentOptions.Model}', because a cost that is not known cannot be limited.",
                nameof(options));
        }

        if (options.AuditLog is FileAuditLog file && RepositoryPath.IsInside(workspaceRoot, file.FilePath))
        {
            throw new ArgumentException(
                "The audit log must lie outside the workspace, where the tools of the agent cannot change it.",
                nameof(options));
        }

        return new(
            options,
            new RunMonitor(logger, options),
            new PermissionEvaluator(options.Permissions, workspaceRoot, extensions?.WorkspaceChangingTools ?? new HashSet<string>()),
            approvalService);
    }

    public ILanguageModel Supervise(ILanguageModel languageModel) =>
        new MeteredLanguageModel(new ResilientLanguageModel(languageModel, options.Retry, Monitor), Monitor);

    public ICommandRunner Supervise(ICommandRunner commandRunner) =>
        new MonitoredCommandRunner(commandRunner, Monitor);

    public IToolExecutor Supervise(IToolExecutor executor, IToolRegistry registry) =>
        new GovernedToolExecutor(executor, registry, evaluator, scope, user, Monitor, options.Secrets, options.Limits.MaxToolOutputCharacters);

    /// <returns>
    /// The criteria for the completion of a coding run. An agent in the read-only mode cannot build, test or review,
    /// so a run of it that changed nothing completes with its answer.
    /// </returns>
    public ICompletionCriteria Supervise(ICompletionCriteria criteria) =>
        ReadsOnly ? new ReadOnlyCompletionCriteria(criteria) : criteria;

    /// <summary>
    /// Determines whether the permissions let the file tools read a file.
    /// </summary>
    public bool CanRead(string path) => evaluator.AllowsReading(path);
}
