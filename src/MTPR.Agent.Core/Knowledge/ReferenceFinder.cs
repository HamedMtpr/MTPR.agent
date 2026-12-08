using MTPR.Agent.Core.Abstractions.Knowledge;
using MTPR.Agent.Core.Abstractions.Repositories;
using MTPR.Agent.Core.Models.Knowledge;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Paths;

namespace MTPR.Agent.Core.Knowledge;

/// <summary>
/// Finds the places where a name occurs as an identifier in the C# files of a workspace.
/// Every search reads the files again, so it follows the changes of the agent, and only the files that contain the name are parsed.
/// </summary>
/// <param name="workspaceRoot">The absolute workspace root.</param>
/// <param name="scanner">Lists the files of the workspace.</param>
/// <param name="options">The limits on the searched files.</param>
public sealed class ReferenceFinder(string workspaceRoot, IRepositoryScanner scanner, KnowledgeOptions options) : IReferenceFinder
{
    private readonly string root = resolveRoot(workspaceRoot);

    /// <inheritdoc />
    public async Task<ReferenceSearchResult> FindAsync(string name, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        var sources = scanner.Scan(root).Where(RepositoryPath.IsCSharpSource).ToList();
        List<SymbolReference> references = [];
        var skipped = Math.Max(0, sources.Count - options.MaxIndexedFiles);

        foreach (var path in sources.Take(options.MaxIndexedFiles))
        {
            var text = await KnowledgeFileReader.ReadAsync(Path.Combine(root, path), options.MaxFileBytes, cancellationToken);

            if (text is null)
            {
                skipped++;
            }
            else if (text.Contains(name, StringComparison.Ordinal))
            {
                references.AddRange(ReferenceSyntax.Find(path, text, name));
            }
        }

        return new(references, skipped);
    }

    private static string resolveRoot(string workspaceRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workspaceRoot);

        return Path.GetFullPath(workspaceRoot);
    }
}
