using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Agents;
using MTPR.Agent.Core.Executors;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Monitoring;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Parsers;
using MTPR.Agent.Core.Policies;
using MTPR.Agent.Core.Registries;
using MTPR.Agent.Core.Tools;
using MTPR.Agent.Core.Validators;
using MTPR.Agent.Core.Workflows;

namespace MTPR.Agent.Core.Factories;

/// <summary>
/// Composition root of the workflows of the agent: routines that run the tools of the agent without a model.
/// </summary>
public static class WorkflowRunnerFactory
{
    /// <summary>
    /// Creates a runner of the workflows of a workspace.
    /// </summary>
    /// <param name="workspaceRoot">The workspace root that the tools are confined to.</param>
    /// <param name="commandRunner">Runs external processes.</param>
    /// <param name="approvalService">Asks the user before a tool runs a program.</param>
    /// <param name="logger">Receives the events of the workflows.</param>
    /// <param name="options">The options of the agent, whose model names the price of a cost limit.</param>
    /// <param name="production">
    /// What the agent needs when it works for real. Every tool call, command and approval of a workflow then passes through its permissions,
    /// its limits, its audit log and its secrets, as those of the agent do, and the outcome carries the report of what the workflow used.
    /// </param>
    /// <returns>The runner.</returns>
    /// <exception cref="ArgumentException">The production options limit the cost without a price for the model, or their audit log lies inside the workspace.</exception>
    public static WorkflowRunner Create(
        string workspaceRoot,
        ICommandRunner commandRunner,
        IApprovalService approvalService,
        IAgentLogger logger,
        AgentOptions options,
        ProductionOptions? production = null)
    {
        var supervision = production is null ? null : RunSupervision.Start(production, workspaceRoot, approvalService, logger, options, extensions: null);
        var commands = supervision?.Supervise(commandRunner) ?? commandRunner;
        var approvals = supervision?.ApprovalService ?? approvalService;
        IAgentLogger events = supervision?.Monitor ?? logger;
        var session = new CodingSession();
        var pathPolicy = new WorkspacePathPolicy(workspaceRoot);
        var buildParser = new BuildDiagnosticParser();

        // The tools as they are, with the settings that they take: a test run without coverage, because a workflow reviews nothing.
        ToolRegistry registry = new(
        [
            new BuildProjectTool(pathPolicy, commands, approvals, workspaceRoot, session, buildParser),
            new RunTestsTool(pathPolicy, commands, approvals, workspaceRoot, session, new TestFailureParser(), buildParser),
        ]);
        IToolExecutor executor = new ToolExecutor(registry, new JsonSchemaValidator());

        if (supervision is not null)
        {
            executor = supervision.Supervise(executor, registry);
        }

        return new(new VerifyModuleWorkflow(workspaceRoot, executor, events, session), events, supervision?.Monitor);
    }
}
