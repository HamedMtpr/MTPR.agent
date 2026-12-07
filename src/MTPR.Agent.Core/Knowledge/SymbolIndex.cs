using MTPR.Agent.Core.Abstractions.Knowledge;
using MTPR.Agent.Core.Abstractions.Repositories;
using MTPR.Agent.Core.Models.Knowledge;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Paths;

namespace MTPR.Agent.Core.Knowledge;

/// <summary>
/// Indexes the types and members that the C# files of a workspace declare.
/// Every query reads the files again, so the index follows the changes of the agent, and only changed files are parsed again.
/// </summary>
/// <param name="workspaceRoot">The absolute workspace root.</param>
/// <param name="scanner">Lists the files of the workspace.</param>
/// <param name="options">The limits on the indexed files.</param>
public sealed class SymbolIndex(string workspaceRoot, IRepositoryScanner scanner, KnowledgeOptions options) : ISymbolIndex
{
    private readonly string root = resolveRoot(workspaceRoot);
    private readonly FileKnowledgeCache<SourceFileSymbols> cache = new(CSharpSymbolParser.Parse);

    /// <inheritdoc />
    public async Task<SymbolIndexSnapshot> GetSnapshotAsync(CancellationToken cancellationToken)
    {
        var sources = scanner.Scan(root).Where(RepositoryPath.IsCSharpSource).ToList();
        var files = sources
            .Take(options.MaxIndexedFiles)
            .Select(path => new KnowledgeFile(path, Path.Combine(root, path)))
            .ToList();
        var (values, skipped) = await cache.RefreshAsync(files, options.MaxFileBytes, cancellationToken);

        return new(values, skipped + sources.Count - files.Count);
    }

    private static string resolveRoot(string workspaceRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workspaceRoot);

        return Path.GetFullPath(workspaceRoot);
    }
}
