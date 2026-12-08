using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Agents;
using MTPR.Agent.Core.Abstractions.Extensions;
using MTPR.Agent.Core.Builders;
using MTPR.Agent.Core.Knowledge;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Parsers;
using MTPR.Agent.Core.Paths;
using MTPR.Agent.Core.Policies;
using MTPR.Agent.Core.Scanners;
using MTPR.Agent.Core.Tools;

namespace MTPR.Agent.Core.Factories;

/// <summary>
/// Composition root that wires the knowledge of a workspace: its indexes, its memory, their tools and their context.
/// </summary>
public static class WorkspaceKnowledgeFactory
{
    /// <summary>
    /// Creates the knowledge of a workspace. Nothing is read before the first tool call or the first run.
    /// </summary>
    /// <param name="workspaceRoot">The absolute workspace root.</param>
    /// <param name="options">Decides what is indexed, remembered and added to the instructions of a run.</param>
    /// <param name="logger">Receives what the knowledge added to a run and what failed.</param>
    /// <returns>The knowledge to pass to the tool registry and runner factories.</returns>
    /// <exception cref="ArgumentException">The memory file lies inside the workspace.</exception>
    public static WorkspaceKnowledge Create(string workspaceRoot, KnowledgeOptions options, IAgentLogger logger)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workspaceRoot);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(logger);

        if (options.MemoryFile is not null && RepositoryPath.IsInside(workspaceRoot, options.MemoryFile))
        {
            throw new ArgumentException(
                "The memory file must lie outside the workspace, because every file inside the workspace is part of the changes of a task.",
                nameof(options));
        }

        var scanner = new RepositoryScanner();
        var symbols = new SymbolIndex(workspaceRoot, scanner, options);
        var documentation = new DocumentationIndex(workspaceRoot, scanner, options);
        var graph = new DependencyGraphAnalyzer(workspaceRoot, scanner, new ProjectParser());
        var architecture = new ArchitectureAnalyzer(graph, symbols);

        var pathPolicy = new WorkspacePathPolicy(workspaceRoot);

        List<ITool> tools =
        [
            new FindSymbolsTool(symbols, pathPolicy, workspaceRoot),
            new FindReferencesTool(new ReferenceFinder(workspaceRoot, scanner, options), pathPolicy, workspaceRoot),
            new SearchCodeTool(symbols),
            new SearchDocumentationTool(documentation),
            new GetDependencyGraphTool(graph),
            new DescribeArchitectureTool(architecture)
        ];
        List<IContextProvider> sources = [new ArchitectureContextProvider(architecture)];
        RunJournal? journal = null;

        if (options.MemoryFile is not null)
        {
            var memory = new FileMemoryStore(options.MemoryFile, options.MaxMemoryEntries);

            tools.Add(new RememberTool(memory, options.TimeProvider));
            tools.Add(new RecallTool(memory));
            sources.Add(new MemoryContextProvider(memory));
            journal = new RunJournal(memory, options.TimeProvider);
        }

        if (options.RetrieveKnowledgeForTask)
        {
            sources.Add(new RetrievedKnowledgeContextProvider(documentation, options.MaxRetrievedSections));
        }

        return new WorkspaceKnowledge(tools, new KnowledgeContextBuilder(sources, options, logger), journal);
    }
}
