using System.Text.Json.Nodes;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Agents;
using MTPR.Agent.Core.Abstractions.Knowledge;
using MTPR.Agent.Core.Auditing;
using MTPR.Agent.Core.Configuration;
using MTPR.Agent.Core.Factories;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Policies;
using MTPR.Agent.Core.Runners;
using MTPR.Agent.Core.Workflows;

namespace MTPR.Agent.Hosting;

/// <summary>
/// Does what a host of the agent does when a run starts: from the configuration it creates the command runner in its sandbox,
/// the audit log and the production options. The runners that it assembles work under them. This is the one place
/// where the agent is assembled: the evaluation runner and the agent service both start their runs through a session.
/// </summary>
internal sealed class AgentAssembly : IDisposable
{
    private readonly string workspace;
    private readonly ProcessCommandRunner commands;
    private readonly CommandAllowListPolicy commandPolicy;
    private readonly FileAuditLog? auditLog;
    private readonly ProductionOptions production;
    private readonly TimeProvider timeProvider;

    private AgentAssembly(AgentConfiguration configuration, string workspace, SandboxOptions sandbox, FileAuditLog? auditLog, TimeProvider timeProvider)
    {
        Configuration = configuration;
        this.workspace = workspace;
        this.auditLog = auditLog;
        this.timeProvider = timeProvider;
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
    /// Prepares the sandbox and opens the audit log of a run.
    /// </summary>
    /// <param name="configuration">The settings of the run.</param>
    /// <param name="workspace">The workspace root.</param>
    /// <param name="timeProvider">The clock of the entries that the session host writes.</param>
    /// <returns>The assembly, which the caller disposes to close the audit log.</returns>
    /// <exception cref="ArgumentException">A configuration file lies inside the workspace.</exception>
    /// <exception cref="HostingException">The audit log cannot be opened in the directory that the settings name.</exception>
    public static AgentAssembly Start(AgentConfiguration configuration, string workspace, TimeProvider timeProvider)
    {
        // The sandbox refuses a configuration file inside the workspace before the audit log is opened.
        var sandbox = configuration.CreateSandboxOptions(workspace);
        var auditLog = configuration.AuditDirectory is { } directory ? openLog(directory, configuration.GetAuditKey()) : null;

        return new(configuration, workspace, sandbox, auditLog, timeProvider);
    }

    /// <summary>
    /// Assembles the runner of a coding task, or, with a conversation, the runner that answers its next message.
    /// </summary>
    /// <exception cref="ArgumentException">The production options cannot be used for the model of the run.</exception>
    public AgentRunner CreateCodingRunner(
        ILanguageModel model,
        IApprovalService approval,
        IAgentLogger logger,
        IWorkspaceKnowledge? knowledge,
        AgentConversation? conversation) =>
        AgentRunnerFactory.CreateForCoding(
            model,
            workspace,
            commands,
            commandPolicy,
            approval,
            logger,
            Configuration.Agent,
            knowledge: knowledge,
            production: production,
            conversation: conversation);

    /// <summary>
    /// Assembles the runner of an engineering task.
    /// </summary>
    /// <exception cref="ArgumentException">The checkpoint directory lies inside the workspace, or the production options cannot be used for the model of the run.</exception>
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
    /// Assembles the runner of the workflows, which call no model. Their tools work under the same sandbox, permissions, limits and audit log
    /// as those of the agent.
    /// </summary>
    /// <exception cref="ArgumentException">The production options cannot be used for the model of the configuration.</exception>
    public WorkflowRunner CreateWorkflowRunner(IApprovalService approval, IAgentLogger logger) =>
        WorkflowRunnerFactory.Create(workspace, commands, approval, logger, Configuration.Agent, production);

    /// <summary>
    /// Writes an entry of the session host to the audit log of the run. Its texts are names and identifiers, never what a user wrote.
    /// Nothing is written when the configuration names no directory for the audit logs.
    /// </summary>
    /// <param name="run">The run.</param>
    /// <param name="kind">What happened.</param>
    /// <param name="data">The details.</param>
    public void Audit(string run, string kind, JsonObject data) => auditLog?.Write(new(timeProvider.GetUtcNow(), run, kind, data));

    /// <summary>
    /// Closes the audit log.
    /// </summary>
    public void Dispose() => auditLog?.Dispose();

    private static FileAuditLog openLog(string directory, byte[]? key)
    {
        try
        {
            return new(directory, key: key);
        }
        catch (Exception exception)
        {
            // A drive that is not there, a right that is missing, a file in the place of the directory: whatever it is, only somebody who knows
            // the directory can repair it.
            throw new HostingException($"The audit log cannot be opened in '{directory}'. {exception.Message}", exception);
        }
    }
}
