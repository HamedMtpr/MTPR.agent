using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Analyzers;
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
    /// <summary>
    /// Creates a registry with every built-in tool bound to the workspace.
    /// </summary>
    /// <param name="workspaceRoot">The workspace root that tools are confined to.</param>
    /// <param name="commandRunner">Runs external processes.</param>
    /// <param name="commandPolicy">Decides which commands may run.</param>
    /// <param name="approvalService">Asks the user before changing operations.</param>
    /// <param name="analysisOptions">Limits applied to repository analysis.</param>
    /// <returns>An immutable tool registry.</returns>
    public static ToolRegistry Create(
        string workspaceRoot,
        ICommandRunner commandRunner,
        ICommandPolicy commandPolicy,
        IApprovalService approvalService,
        RepositoryAnalysisOptions? analysisOptions = null)
    {
        var pathPolicy = new WorkspacePathPolicy(workspaceRoot);
        var repositoryAnalyzer = createRepositoryAnalyzer(commandRunner, analysisOptions ?? new());

        return new ToolRegistry(
        [
            new ListDirectoryTool(pathPolicy),
            new ReadFileTool(pathPolicy),
            new SearchFilesTool(pathPolicy),
            new WriteFileTool(pathPolicy, approvalService),
            new GitTool(pathPolicy, commandRunner, approvalService, workspaceRoot),
            new RunCommandTool(commandPolicy, commandRunner, approvalService, workspaceRoot),
            new AnalyzeRepositoryTool(pathPolicy, repositoryAnalyzer)
        ]);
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
}
