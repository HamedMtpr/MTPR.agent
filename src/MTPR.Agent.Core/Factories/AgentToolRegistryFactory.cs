using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Coding;
using MTPR.Agent.Core.Abstractions.Extensions;
using MTPR.Agent.Core.Abstractions.Knowledge;
using MTPR.Agent.Core.Analyzers;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Parsers;
using MTPR.Agent.Core.Policies;
using MTPR.Agent.Core.Registries;
using MTPR.Agent.Core.Scanners;
using MTPR.Agent.Core.Tools;

namespace MTPR.Agent.Core.Factories;

/// <summary>
/// Composition root that wires the built-in tools, including repository analysis, for a workspace.
/// </summary>
public static class AgentToolRegistryFactory
{
    private static readonly HashSet<string> fileTools = ["write_file", "edit_file", "move_file", "delete_file"];

    // These can change more than the files of the workspace, such as the packages that a build uses or the history of the repository.
    private static readonly HashSet<string> commandTools = ["run_command", "git"];

    // What these tools return is evidence for the reviewer of a task: it comes from documentation that is no part of the changes.
    private static readonly HashSet<string> lookupTools = ["search_documentation"];

    /// <summary>
    /// Creates a registry with every built-in tool bound to the workspace.
    /// </summary>
    /// <param name="workspaceRoot">The workspace root that tools are confined to.</param>
    /// <param name="commandRunner">Runs external processes.</param>
    /// <param name="commandPolicy">Decides which commands may run.</param>
    /// <param name="approvalService">Asks the user before changing operations.</param>
    /// <param name="analysisOptions">Limits applied to repository analysis.</param>
    /// <param name="extensions">The active extensions whose tools are added after the built-in tools.</param>
    /// <param name="knowledge">The knowledge of the workspace whose tools are added after the built-in tools and before the tools of the extensions.</param>
    /// <returns>An immutable tool registry.</returns>
    public static ToolRegistry Create(
        string workspaceRoot,
        ICommandRunner commandRunner,
        ICommandPolicy commandPolicy,
        IApprovalService approvalService,
        RepositoryAnalysisOptions? analysisOptions = null,
        IExtensionCatalog? extensions = null,
        IWorkspaceKnowledge? knowledge = null)
    {
        var tools = createTools(workspaceRoot, commandRunner, commandPolicy, approvalService, analysisOptions, canRead: null);

        if (knowledge is not null)
        {
            tools.AddRange(knowledge.Tools);
        }

        if (extensions is not null)
        {
            tools.AddRange(extensions.Tools);
        }

        return new ToolRegistry(tools);
    }

    /// <summary>
    /// Creates a registry with the built-in tools plus the autonomous coding tools.
    /// </summary>
    /// <param name="workspaceRoot">The workspace root that tools are confined to.</param>
    /// <param name="commandRunner">Runs external processes.</param>
    /// <param name="commandPolicy">Decides which commands may run.</param>
    /// <param name="approvalService">Asks the user before changing operations.</param>
    /// <param name="session">Receives the plan and the build and test results of the task.</param>
    /// <param name="criteria">Decides when the task may be completed.</param>
    /// <param name="analysisOptions">Limits applied to repository analysis.</param>
    /// <param name="substantiveReviewer">Separate reviewer for substantive independent review.</param>
    /// <param name="extensions">
    /// The active extensions whose tools are added after the coding tools.
    /// Their tools that can change workspace files discard the build, test and review results of the session.
    /// </param>
    /// <param name="knowledge">
    /// The knowledge of the workspace whose tools are added after the coding tools and before the tools of the extensions.
    /// They only read, so they keep the build, test and review results of the session. What a search of the documentation returns
    /// is kept by the session for the reviewer of the task.
    /// </param>
    /// <returns>An immutable tool registry.</returns>
    public static ToolRegistry CreateForCoding(
        string workspaceRoot,
        ICommandRunner commandRunner,
        ICommandPolicy commandPolicy,
        IApprovalService approvalService,
        CodingSession session,
        ICompletionCriteria criteria,
        RepositoryAnalysisOptions? analysisOptions = null,
        ISubstantiveReviewer? substantiveReviewer = null,
        IExtensionCatalog? extensions = null,
        IWorkspaceKnowledge? knowledge = null) =>
        CreateForCoding(
            workspaceRoot,
            commandRunner,
            commandPolicy,
            approvalService,
            session,
            criteria,
            analysisOptions,
            substantiveReviewer,
            extensions,
            knowledge,
            canRead: null);

    /// <summary>
    /// Creates the registry of <see cref="CreateForCoding(string, ICommandRunner, ICommandPolicy, IApprovalService, CodingSession, ICompletionCriteria, RepositoryAnalysisOptions?, ISubstantiveReviewer?, IExtensionCatalog?, IWorkspaceKnowledge?)"/>
    /// with a search that reads only the files that the permissions of the agent let it read, and with <c>verify_change</c> when it is switched on.
    /// </summary>
    internal static ToolRegistry CreateForCoding(
        string workspaceRoot,
        ICommandRunner commandRunner,
        ICommandPolicy commandPolicy,
        IApprovalService approvalService,
        CodingSession session,
        ICompletionCriteria criteria,
        RepositoryAnalysisOptions? analysisOptions,
        ISubstantiveReviewer? substantiveReviewer,
        IExtensionCatalog? extensions,
        IWorkspaceKnowledge? knowledge,
        Func<string, bool>? canRead,
        bool verifyChange = false)
    {
        var pathPolicy = new WorkspacePathPolicy(workspaceRoot);
        var buildParser = new BuildDiagnosticParser();
        var tools = createTools(workspaceRoot, commandRunner, commandPolicy, approvalService, analysisOptions, canRead)
            .Select(tool => track(tool, session, workspaceRoot, commandRunner))
            .ToList();

        var repositoryAnalyzer =
            createRepositoryAnalyzer(commandRunner, analysisOptions ?? new());

        var codeReviewer = createCodeReviewer(commandRunner, session, substantiveReviewer);

        tools.Add(new UpdatePlanTool(session));
        tools.Add(new BuildProjectTool(pathPolicy, commandRunner, approvalService, workspaceRoot, session, buildParser));
        tools.Add(
            new RunTestsTool(
                pathPolicy,
                commandRunner,
                approvalService,
                workspaceRoot,
                session,
                new TestFailureParser(),
                buildParser,
                new Reviewers.ReviewChangeInputCollector(commandRunner, session)));
        tools.Add(new ReviewCodeTool(session, codeReviewer, workspaceRoot));

        // The single tools stay: they reproduce a bug and run the tests before the first change, which a verification of a change does not do.
        if (verifyChange)
        {
            tools.Add(new VerifyChangeTool(session, workspaceRoot));
        }

        tools.Add(new CompleteTaskTool(session, criteria));
        tools.AddRange(createEngineeringTools(workspaceRoot, commandRunner, approvalService, session, pathPolicy));

        if (knowledge is not null)
        {
            tools.AddRange(knowledge.Tools.Select(ITool (tool) => lookupTools.Contains(tool.Definition.Name) ? new LookupTrackingTool(tool, session) : tool));
        }

        if (extensions is not null)
        {
            var workspaceChangingTools = extensions.WorkspaceChangingTools;

            tools.AddRange(extensions.Tools.Select(ITool (tool) => workspaceChangingTools.Contains(tool.Definition.Name)
                ? new ChangeTrackingTool(tool, session, workspaceRoot, commandRunner, usePathArgument: false)
                : tool));
        }

        return new ToolRegistry(tools);
    }

    private static ITool track(ITool tool, CodingSession session, string workspaceRoot, ICommandRunner commandRunner)
    {
        var changesOnlyFiles = fileTools.Contains(tool.Definition.Name);

        return changesOnlyFiles || commandTools.Contains(tool.Definition.Name)
            ? new ChangeTrackingTool(tool, session, workspaceRoot, commandRunner, changesOnlyFiles: changesOnlyFiles)
            : tool;
    }

    private static List<ITool> createTools(
        string workspaceRoot,
        ICommandRunner commandRunner,
        ICommandPolicy commandPolicy,
        IApprovalService approvalService,
        RepositoryAnalysisOptions? analysisOptions,
        Func<string, bool>? canRead)
    {
        var pathPolicy = new WorkspacePathPolicy(workspaceRoot);
        var repositoryAnalyzer = createRepositoryAnalyzer(commandRunner, analysisOptions ?? new());

        return
        [
            new ListDirectoryTool(pathPolicy),
            new ReadFileTool(pathPolicy),
            new SearchFilesTool(pathPolicy, canRead),
            new WriteFileTool(pathPolicy, approvalService),
            new EditFileTool(pathPolicy, approvalService),
            new MoveFileTool(pathPolicy, approvalService),
            new DeleteFileTool(pathPolicy, approvalService),
            new GitTool(pathPolicy, commandRunner, approvalService, workspaceRoot),
            new GenerateCommitMessageTool(commandRunner, workspaceRoot),
            new RunCommandTool(commandPolicy, commandRunner, approvalService, workspaceRoot),
            new AnalyzeRepositoryTool(pathPolicy, repositoryAnalyzer)
        ];
    }

    // The tools of the engineering workflows: they record progress and evidence, find what is not tested and manage packages.
    private static List<ITool> createEngineeringTools(
        string workspaceRoot,
        ICommandRunner commandRunner,
        IApprovalService approvalService,
        CodingSession session,
        WorkspacePathPolicy pathPolicy)
    {
        var scanner = new RepositoryScanner();

        return
        [
            new RecordProgressTool(session),
            new FindUntestedCodeTool(session, pathPolicy, workspaceRoot),
            new ListPackagesTool(scanner, pathPolicy, workspaceRoot),

            // The path of an upgrade limits where the version changes, so the changed files are found by comparing the workspace.
            new ChangeTrackingTool(
                new UpdatePackageTool(scanner, pathPolicy, approvalService, session, workspaceRoot),
                session,
                workspaceRoot,
                commandRunner,
                usePathArgument: false,
                changesOnlyFiles: true),
            new PreparePullRequestTool(session, commandRunner, workspaceRoot)
        ];
    }

    private static RepositoryAnalyzer createRepositoryAnalyzer(
        ICommandRunner commandRunner,
        RepositoryAnalysisOptions options) =>
        new RepositoryAnalyzer(
            new RepositoryScanner(),
            new SolutionParser(),
            new ProjectParser(),
            new SourceTreeAnalyzer(),
            new GitAnalyzer(commandRunner),
            new RoslynCodeAnalyzer(),
            options);

    private static Reviewers.CodeReviewer createCodeReviewer(ICommandRunner commandRunner, CodingSession session, ISubstantiveReviewer? substantiveReviewer)
    {
        var gitAnalyzer = new GitAnalyzer(commandRunner);
        var gitDiffAnalyzer = new GitDiffAnalyzer(commandRunner);
        var codeQualityAnalyzer = new CodeQualityAnalyzer();
        var coverageAnalyzer = new CoverageAnalyzer();
        var confidenceScorer = new Reviewers.ConfidenceScorer();
        var independentValidator = new Reviewers.IndependentReviewValidator(
            gitDiffAnalyzer,
            codeQualityAnalyzer,
            confidenceScorer);

        return new Reviewers.CodeReviewer(
            gitAnalyzer,
            gitDiffAnalyzer,
            codeQualityAnalyzer,
            coverageAnalyzer,
            independentValidator,
            new Reviewers.ReviewChangeInputCollector(commandRunner, session),
            substantiveReviewer);
    }
}
