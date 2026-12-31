using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Agents;
using MTPR.Agent.Core.Abstractions.Coding;
using MTPR.Agent.Core.Abstractions.Extensions;
using MTPR.Agent.Core.Abstractions.Knowledge;
using MTPR.Agent.Core.Builders;
using MTPR.Agent.Core.Conversations;
using MTPR.Agent.Core.Engineering;
using MTPR.Agent.Core.Executors;
using MTPR.Agent.Core.Formatters;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Monitoring;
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
    /// <param name="production">
    /// What the agent needs when it works for real: permissions, resource limits, retries of failed model calls, prices, an audit log,
    /// measurements and secrets. Every model call, tool call, command and approval of the runner then passes through them,
    /// and the outcome of a run carries the report of what the runner used. In the read-only mode the instructions describe a run
    /// that ends with an answer, and a run that changed nothing completes with it, without a build, a test run and a review.
    /// </param>
    /// <param name="conversation">
    /// The conversation whose next message the runner answers; <see langword="null"/> for a task of its own. The run then starts with what the messages
    /// before it left, and what it leaves is kept for the next one, for which the host creates another runner with the same conversation.
    /// A message that changed nothing completes with its answer. When the options set no limit for the characters of the conversation,
    /// <see cref="AgentOptions.DefaultMaxConversationCharacters"/> is the limit.
    /// </param>
    /// <returns>A runner bound to a new coding session.</returns>
    /// <exception cref="ArgumentException">
    /// The production options limit the cost without a price for the model, or their audit log lies inside the workspace.
    /// </exception>
    public static AgentRunner CreateForCoding(
        ILanguageModel languageModel,
        string workspaceRoot,
        ICommandRunner commandRunner,
        ICommandPolicy commandPolicy,
        IApprovalService approvalService,
        IAgentLogger logger,
        AgentOptions options,
        IExtensionCatalog? extensions = null,
        IWorkspaceKnowledge? knowledge = null,
        ProductionOptions? production = null,
        AgentConversation? conversation = null)
    {
        if (conversation is not null)
        {
            options = options.ForConversation();
        }

        var parts = Parts.Create(languageModel, workspaceRoot, commandRunner, approvalService, logger, options, extensions, production);
        var session = new CodingSession();
        var criteria = createCriteria(workspaceRoot, parts, session);
        var (runner, _) = compose(
            parts,
            workspaceRoot,
            commandPolicy,
            options,
            session,
            conversation is not null || parts.ReadsOnly ? new AnswerOrChangesCompletionCriteria(criteria) : criteria,
            new CodingSystemPromptBuilder(new SystemPromptBuilder(), parts.ReadsOnly, parts.VerifiesChanges, conversation is not null),
            createContextBuilder([], extensions, knowledge),
            knowledge,
            extensions,
            checkpointer: null,
            conversation is null
                ? null
                : new RunConversation(conversation, session, options, new WorkspaceStateReader(workspaceRoot, parts.CommandRunner), parts.Logger));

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
    /// <param name="production">
    /// What the agent needs when it works for real: permissions, resource limits, retries of failed model calls, prices, an audit log,
    /// measurements and secrets. They cover the whole task, including the tests that run before its first change.
    /// </param>
    /// <returns>A runner for one task, bound to a new coding session.</returns>
    /// <exception cref="ArgumentException">
    /// The checkpoint directory lies inside the workspace, the production options limit the cost without a price for the model,
    /// or their audit log lies inside the workspace.
    /// </exception>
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
        IWorkspaceKnowledge? knowledge = null,
        ProductionOptions? production = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workspaceRoot);
        ArgumentNullException.ThrowIfNull(engineeringOptions);

        if (RepositoryPath.IsInside(workspaceRoot, engineeringOptions.CheckpointDirectory))
        {
            throw new ArgumentException(
                "The checkpoint directory must lie outside the workspace, because every file inside the workspace is part of the changes of a task.",
                nameof(engineeringOptions));
        }

        var parts = Parts.Create(languageModel, workspaceRoot, commandRunner, approvalService, logger, options, extensions, production);
        var session = new CodingSession();
        var criteria = new EngineeringCompletionCriteria(
            createCriteria(workspaceRoot, parts, session),
            engineeringOptions.RequirePullRequest,
            workspaceRoot);
        var checkpointer = new TaskCheckpointer(
            new FileTaskCheckpointStore(engineeringOptions.CheckpointDirectory),
            session,
            engineeringOptions.TimeProvider);
        var (runner, executor) = compose(
            parts,
            workspaceRoot,
            commandPolicy,
            options,
            session,
            criteria,
            new CodingSystemPromptBuilder(new SystemPromptBuilder(), verifyChange: parts.VerifiesChanges),
            createContextBuilder(
                [new EngineeringContextBuilder(session, engineeringOptions.RequirePullRequest, parts.VerifiesChanges)],
                extensions,
                knowledge),
            knowledge,
            extensions,
            checkpointer,
            conversation: null);

        return new EngineeringTaskRunner(runner, executor, checkpointer, session, parts.Logger, engineeringOptions);
    }

    private static VerifiedChangesCompletionCriteria createCriteria(string workspaceRoot, Parts parts, CodingSession session) =>
        new(
            workspaceRoot,
            new SolutionParser(),
            new ProjectParser(),
            new MsBuildCompiledSourceEvaluator(parts.CommandRunner, parts.ApprovalService),
            new ReviewChangeInputCollector(parts.CommandRunner, session));

    private static (AgentRunner Runner, IToolExecutor Executor) compose(
        Parts parts,
        string workspaceRoot,
        ICommandPolicy commandPolicy,
        AgentOptions options,
        CodingSession session,
        ICompletionCriteria criteria,
        ISystemPromptBuilder promptBuilder,
        IContextBuilder? contextBuilder,
        IWorkspaceKnowledge? knowledge,
        IExtensionCatalog? extensions,
        IRunCheckpointer? checkpointer,
        IRunConversation? conversation)
    {
        var registry = AgentToolRegistryFactory.CreateForCoding(
            workspaceRoot,
            parts.CommandRunner,
            commandPolicy,
            parts.ApprovalService,
            session,
            criteria,
            analysisOptions: null,
            new SubstantiveReviewer(parts.LanguageModel, options),
            extensions,
            knowledge,
            parts.Supervision is null ? null : parts.Supervision.CanRead,
            parts.VerifiesChanges);
        IToolExecutor executor = new ToolExecutor(registry, new JsonSchemaValidator());

        if (parts.Supervision is not null)
        {
            executor = parts.Supervision.Supervise(executor, registry);
        }

        var runner = new AgentRunner(
            parts.LanguageModel,
            registry,
            executor,
            new ToolCallParser(),
            promptBuilder,
            new ToolResultFormatter(),
            parts.Logger,
            options,
            criteria,
            session,
            contextBuilder,
            knowledge?.RunJournal,
            checkpointer,
            parts.Supervision?.Monitor,
            conversation);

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

    /// <summary>
    /// The parts of the agent as a runner uses them: as the host passed them, or, with production options, watched and restricted.
    /// </summary>
    private sealed record Parts(
        ILanguageModel LanguageModel,
        ICommandRunner CommandRunner,
        IApprovalService ApprovalService,
        IAgentLogger Logger,
        RunSupervision? Supervision,
        bool VerifyChange)
    {
        /// <summary>
        /// Gets whether the permissions are read-only. Such an agent can neither build nor test, so its instructions describe a run
        /// that ends with an answer, and a run that changed nothing completes with it.
        /// </summary>
        public bool ReadsOnly => Supervision is { ReadsOnly: true };

        /// <summary>
        /// Gets whether the runner is offered <c>verify_change</c>: when the options switch it on and the permissions are not read-only,
        /// because an agent that only reads has nothing to verify.
        /// </summary>
        public bool VerifiesChanges => VerifyChange && !ReadsOnly;

        public static Parts Create(
            ILanguageModel languageModel,
            string workspaceRoot,
            ICommandRunner commandRunner,
            IApprovalService approvalService,
            IAgentLogger logger,
            AgentOptions options,
            IExtensionCatalog? extensions,
            ProductionOptions? production)
        {
            if (production is null)
            {
                return new(languageModel, commandRunner, approvalService, logger, null, options.VerifyChange);
            }

            var supervision = RunSupervision.Start(production, workspaceRoot, approvalService, logger, options, extensions);

            return new(
                supervision.Supervise(languageModel),
                supervision.Supervise(commandRunner),
                supervision.ApprovalService,
                supervision.Monitor,
                supervision,
                options.VerifyChange);
        }
    }
}
