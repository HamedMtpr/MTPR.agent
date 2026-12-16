using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Agents;
using MTPR.Agent.Core.Abstractions.Knowledge;
using MTPR.Agent.Core.Auditing;
using MTPR.Agent.Core.Configuration;
using MTPR.Agent.Core.Factories;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Policies;
using MTPR.Agent.Core.Runners;

namespace MTPR.Agent.Evaluation.Running;

/// <summary>
/// Does what a host of the agent does when it starts: it reads the configuration, and creates the command runner in its sandbox,
/// the audit log and the production options from it. The runners that it assembles work under them.
/// </summary>
internal sealed class AgentHost : IDisposable
{
    private readonly string workspace;
    private readonly ProcessCommandRunner commands;
    private readonly CommandAllowListPolicy commandPolicy;
    private readonly FileAuditLog auditLog;
    private readonly ProductionOptions production;

    private AgentHost(AgentConfiguration configuration, string workspace, SandboxOptions sandbox, FileAuditLog auditLog)
    {
        Configuration = configuration;
        this.workspace = workspace;
        this.auditLog = auditLog;
        commands = new(sandbox);

        // The commands that the agent may ask for are the programs that the sandbox starts.
        commandPolicy = new(sandbox.AllowedExecutables);
        production = configuration.CreateProductionOptions(workspace, auditLog);
    }

    /// <summary>
    /// Gets the settings in effect.
    /// </summary>
    public AgentConfiguration Configuration { get; }

    /// <summary>
    /// Starts a host for a workspace.
    /// </summary>
    /// <param name="settingsFiles">The configuration files, the most general one first. They name the directory of the audit logs.</param>
    /// <param name="environment">The environment variables that set single settings and that hold the secrets.</param>
    /// <param name="workspace">The workspace root.</param>
    /// <returns>The host, which the caller disposes to close its audit log.</returns>
    /// <exception cref="Core.Exceptions.ConfigurationException">The configuration cannot be used.</exception>
    /// <exception cref="ArgumentException">A configuration file lies inside the workspace.</exception>
    public static AgentHost Start(IEnumerable<string> settingsFiles, IReadOnlyDictionary<string, string> environment, string workspace)
    {
        var configuration = AgentConfigurationLoader.Load(settingsFiles, environment);
        var sandbox = configuration.CreateSandboxOptions(workspace);

        return new(configuration, workspace, sandbox, new(configuration.AuditDirectory!, key: configuration.GetAuditKey()));
    }

    /// <summary>
    /// Assembles the runner of a coding task.
    /// </summary>
    /// <exception cref="ArgumentException">The production options cannot be used for the model of the run.</exception>
    public AgentRunner CreateCodingRunner(ILanguageModel model, IApprovalService approval, IAgentLogger logger, IWorkspaceKnowledge? knowledge) =>
        AgentRunnerFactory.CreateForCoding(
            model,
            workspace,
            commands,
            commandPolicy,
            approval,
            logger,
            Configuration.Agent,
            knowledge: knowledge,
            production: production);

    /// <summary>
    /// Assembles the runner of an engineering task.
    /// </summary>
    /// <exception cref="ArgumentException">The production options cannot be used for the model of the run.</exception>
    public EngineeringTaskRunner CreateEngineeringRunner(
        ILanguageModel model,
        IApprovalService approval,
        IAgentLogger logger,
        IWorkspaceKnowledge? knowledge,
        string checkpointDirectory) =>
        AgentRunnerFactory.CreateForEngineering(
            model,
            workspace,
            commands,
            commandPolicy,
            approval,
            logger,
            Configuration.Agent,
            new(checkpointDirectory),
            knowledge: knowledge,
            production: production);

    /// <summary>
    /// Closes the audit log.
    /// </summary>
    public void Dispose() => auditLog.Dispose();
}
