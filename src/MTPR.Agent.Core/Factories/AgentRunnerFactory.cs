using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Agents;
using MTPR.Agent.Core.Abstractions.Extensions;
using MTPR.Agent.Core.Builders;
using MTPR.Agent.Core.Executors;
using MTPR.Agent.Core.Formatters;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Parsers;
using MTPR.Agent.Core.Policies;
using MTPR.Agent.Core.Runners;
using MTPR.Agent.Core.Reviewers;
using MTPR.Agent.Core.Validators;

namespace MTPR.Agent.Core.Factories;

/// <summary>
/// Composition root that wires an autonomous coding runner whose tools, session and completion criteria agree.
/// </summary>
public static class AgentRunnerFactory
{
    /// <summary>
    /// Creates a runner that cannot finish a task before the changes are built and tested.
    /// </summary>
    /// <param name="languageModel">The model that reasons about the task.</param>
    /// <param name="workspaceRoot">The workspace root that tools are confined to.</param>
    /// <param name="commandRunner">Runs external processes.</param>
    /// <param name="commandPolicy">Decides which commands may run.</param>
    /// <param name="approvalService">Asks the user before changing operations.</param>
    /// <param name="logger">Receives the events of the run.</param>
    /// <param name="options">Limits and model settings of the run.</param>
    /// <param name="extensions">
    /// The active extensions. Their tools are added to the built-in tools and their context is added to the instructions of every run.
    /// </param>
    /// <returns>A runner bound to a new coding session.</returns>
    public static AgentRunner CreateForCoding(
        ILanguageModel languageModel,
        string workspaceRoot,
        ICommandRunner commandRunner,
        ICommandPolicy commandPolicy,
        IApprovalService approvalService,
        IAgentLogger logger,
        AgentOptions options,
        IExtensionCatalog? extensions = null)
    {
        var session = new CodingSession();
        var criteria = new VerifiedChangesCompletionCriteria(
            workspaceRoot,
            new SolutionParser(),
            new ProjectParser(),
            new MsBuildCompiledSourceEvaluator(commandRunner, approvalService),
            new ReviewChangeInputCollector(commandRunner, session));
        var registry = AgentToolRegistryFactory.CreateForCoding(
            workspaceRoot,
            commandRunner,
            commandPolicy,
            approvalService,
            session,
            criteria,
            substantiveReviewer:
                new SubstantiveReviewer(languageModel, options),
            extensions: extensions);

        return new AgentRunner(
            languageModel,
            registry,
            new ToolExecutor(registry, new JsonSchemaValidator()),
            new ToolCallParser(),
            new CodingSystemPromptBuilder(new SystemPromptBuilder()),
            new ToolResultFormatter(),
            logger,
            options,
            criteria,
            session,
            extensions is null ? null : new ExtensionContextBuilder(extensions));
    }
}
