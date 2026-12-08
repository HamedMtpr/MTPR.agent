using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Agents;
using MTPR.Agent.Core.Abstractions.Coding;
using MTPR.Agent.Core.Abstractions.Extensions;
using MTPR.Agent.Core.Abstractions.Knowledge;
using MTPR.Agent.Core.Builders;
using MTPR.Agent.Core.Engineering;
using MTPR.Agent.Core.Executors;
using MTPR.Agent.Core.Formatters;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Parsers;
using MTPR.Agent.Core.Paths;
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
    /// <param name="knowledge">
    /// The knowledge of the workspace. Its tools are added to the built-in tools, its context is added to the instructions of every run
    /// in front of the context of the extensions, and its journal receives the outcome of every run.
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
        IExtensionCatalog? extensions = null,
        IWorkspaceKnowledge? knowledge = null)
    {
        var session = new CodingSession();
        var criteria = createCriteria(workspaceRoot, commandRunner, approvalService, session);
        var (runner, _) = compose(
            languageModel,
            workspaceRoot,
            commandRunner,
            commandPolicy,
            approvalService,
            logger,
            options,
            session,
            criteria,
            createContextBuilder([], extensions, knowledge),
            knowledge,
            extensions,
            checkpointer: null);

        return runner;
    }

    /// <summary>
    /// Creates a runner for one engineering task: a feature, a refactoring, a bug fix, a regression fix, test generation,
    /// a migration or a dependency upgrade. On top of the coding runner, the kind of the task selects its workflow and the evidence
    /// that its completion needs, the state of the task is saved in a checkpoint after every iteration, and a task that stopped can be continued.
    /// </summary>
    /// <param name="languageModel">The model that reasons about the task.</param>
    /// <param name="workspaceRoot">The workspace root that tools are confined to.</param>
    /// <param name="commandRunner">Runs external processes.</param>
    /// <param name="commandPolicy">Decides which commands may run.</param>
    /// <param name="approvalService">Asks the user before changing operations.</param>
    /// <param name="logger">Receives the events of the task.</param>
    /// <param name="options">Limits and model settings of a run.</param>
    /// <param name="engineeringOptions">Where the checkpoints are kept and what a task needs before it starts and completes.</param>
    /// <param name="extensions">
    /// The active extensions. Their tools are added to the built-in tools and their context is added to the instructions of every run.
    /// </param>
    /// <param name="knowledge">
    /// The knowledge of the workspace. Its tools are added to the built-in tools, its context follows the workflow of the task
    /// in the instructions of every run, and its journal receives the outcome of every run.
    /// </param>
    /// <returns>A runner for one task, bound to a new coding session.</returns>
    /// <exception cref="ArgumentException">The checkpoint directory lies inside the workspace.</exception>
    public static EngineeringTaskRunner CreateForEngineering(
        ILanguageModel languageModel,
        string workspaceRoot,
        ICommandRunner commandRunner,
        ICommandPolicy commandPolicy,
        IApprovalService approvalService,
        IAgentLogger logger,
        AgentOptions options,
        EngineeringOptions engineeringOptions,
        IExtensionCatalog? extensions = null,
        IWorkspaceKnowledge? knowledge = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workspaceRoot);
        ArgumentNullException.ThrowIfNull(engineeringOptions);

        if (RepositoryPath.IsInside(workspaceRoot, engineeringOptions.CheckpointDirectory))
        {
            throw new ArgumentException(
                "The checkpoint directory must lie outside the workspace, because every file inside the workspace is part of the changes of a task.",
                nameof(engineeringOptions));
        }

        var session = new CodingSession();
        var criteria = new EngineeringCompletionCriteria(
            createCriteria(workspaceRoot, commandRunner, approvalService, session),
            engineeringOptions.RequirePullRequest);
        var checkpointer = new TaskCheckpointer(
            new FileTaskCheckpointStore(engineeringOptions.CheckpointDirectory),
            session,
            engineeringOptions.TimeProvider);
        var (runner, executor) = compose(
            languageModel,
            workspaceRoot,
            commandRunner,
            commandPolicy,
            approvalService,
            logger,
            options,
            session,
            criteria,
            createContextBuilder([new EngineeringContextBuilder(session, engineeringOptions.RequirePullRequest)], extensions, knowledge),
            knowledge,
            extensions,
            checkpointer);

        return new EngineeringTaskRunner(runner, executor, checkpointer, session, logger, engineeringOptions);
    }

    private static VerifiedChangesCompletionCriteria createCriteria(
        string workspaceRoot,
        ICommandRunner commandRunner,
        IApprovalService approvalService,
        CodingSession session) =>
        new(
            workspaceRoot,
            new SolutionParser(),
            new ProjectParser(),
            new MsBuildCompiledSourceEvaluator(commandRunner, approvalService),
            new ReviewChangeInputCollector(commandRunner, session));

    private static (AgentRunner Runner, ToolExecutor Executor) compose(
        ILanguageModel languageModel,
        string workspaceRoot,
        ICommandRunner commandRunner,
        ICommandPolicy commandPolicy,
        IApprovalService approvalService,
        IAgentLogger logger,
        AgentOptions options,
        CodingSession session,
        ICompletionCriteria criteria,
        IContextBuilder? contextBuilder,
        IWorkspaceKnowledge? knowledge,
        IExtensionCatalog? extensions,
        IRunCheckpointer? checkpointer)
    {
        var registry = AgentToolRegistryFactory.CreateForCoding(
            workspaceRoot,
            commandRunner,
            commandPolicy,
            approvalService,
            session,
            criteria,
            substantiveReviewer:
                new SubstantiveReviewer(languageModel, options),
            extensions: extensions,
            knowledge: knowledge);
        var executor = new ToolExecutor(registry, new JsonSchemaValidator());
        var runner = new AgentRunner(
            languageModel,
            registry,
            executor,
            new ToolCallParser(),
            new CodingSystemPromptBuilder(new SystemPromptBuilder()),
            new ToolResultFormatter(),
            logger,
            options,
            criteria,
            session,
            contextBuilder,
            knowledge?.RunJournal,
            checkpointer);

        return (runner, executor);
    }

    // The context of the extensions comes last, so that it stays at the end of the instructions as before.
    private static CompositeContextBuilder? createContextBuilder(
        List<IContextBuilder> builders,
        IExtensionCatalog? extensions,
        IWorkspaceKnowledge? knowledge)
    {
        if (knowledge is not null)
        {
            builders.Add(knowledge.ContextBuilder);
        }

        if (extensions is not null)
        {
            builders.Add(new ExtensionContextBuilder(extensions));
        }

        return builders.Count == 0 ? null : new CompositeContextBuilder(builders);
    }
}
