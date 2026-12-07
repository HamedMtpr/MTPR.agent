using MTPR.Agent.Core.Abstractions.Knowledge;
using MTPR.Agent.Core.Abstractions.Repositories;
using MTPR.Agent.Core.Models.Knowledge;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Paths;

namespace MTPR.Agent.Core.Knowledge;

/// <summary>
/// Indexes the Markdown files of a workspace and of the configured knowledge directories by their sections,
/// and finds the sections that match a question best. Every search reads the files again, and only changed files are split again.
/// </summary>
/// <param name="workspaceRoot">The absolute workspace root.</param>
/// <param name="scanner">Lists the files of a directory.</param>
/// <param name="options">The knowledge directories and the limits on the indexed files.</param>
public sealed class DocumentationIndex(string workspaceRoot, IRepositoryScanner scanner, KnowledgeOptions options) : IDocumentationIndex
{
    private readonly string root = resolveRoot(workspaceRoot);
    private readonly FileKnowledgeCache<IReadOnlyList<DocumentSection>> cache = new(MarkdownSectionParser.Parse);

    /// <inheritdoc />
    public async Task<IReadOnlyList<DocumentSection>> SearchAsync(string query, int limit, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);

        // A file of the workspace is known by its relative path, so that the agent can read it. Other files keep their absolute path.
        var files = listFiles(root, string.Empty)
            .Concat(options.KnowledgeDirectories.SelectMany(directory => listFiles(directory, $"{directory.Replace('\\', '/')}/")))
            .Take(options.MaxIndexedFiles)
            .ToList();
        var (values, _) = await cache.RefreshAsync(files, options.MaxFileBytes, cancellationToken);
        var sections = values.SelectMany(sectionsOfFile => sectionsOfFile).ToList();

        // The title counts twice: a section about a subject usually names it in its heading.
        return RelevanceRanker.Rank(sections, section => $"{section.Title} {section.Title} {section.Path} {section.Content}", query, limit);
    }

    private IEnumerable<KnowledgeFile> listFiles(string directory, string prefix) =>
        Directory.Exists(directory)
            ? scanner
                .Scan(directory)
                .Where(RepositoryPath.IsMarkdown)
                .Select(path => new KnowledgeFile($"{prefix}{path}", Path.Combine(directory, path)))
            : [];

    private static string resolveRoot(string workspaceRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workspaceRoot);

        return Path.GetFullPath(workspaceRoot);
    }
}
