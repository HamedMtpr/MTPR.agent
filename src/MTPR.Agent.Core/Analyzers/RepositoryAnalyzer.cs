using MTPR.Agent.Core.Abstractions.Repositories;
using MTPR.Agent.Core.Models.Repositories;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Paths;

namespace MTPR.Agent.Core.Analyzers;

/// <summary>
/// Combines scanning, solution and project parsing, tree analysis, git analysis and Roslyn analysis.
/// </summary>
public sealed class RepositoryAnalyzer(
    IRepositoryScanner scanner,
    ISolutionParser solutionParser,
    IProjectParser projectParser,
    ISourceTreeAnalyzer sourceTreeAnalyzer,
    IGitAnalyzer gitAnalyzer,
    ICodeAnalyzer codeAnalyzer,
    RepositoryAnalysisOptions options) : IRepositoryAnalyzer
{
    /// <summary>
    /// Gets the git analyzer.
    /// </summary>
    public IGitAnalyzer GitAnalyzer { get; } = gitAnalyzer;

    /// <summary>
    /// Gets the code analyzer.
    /// </summary>
    public ICodeAnalyzer CodeAnalyzer { get; } = codeAnalyzer;
    /// <inheritdoc />
    public async Task<RepositoryInfo> AnalyzeAsync(string root, CancellationToken cancellationToken)
    {
        var files = scanner.Scan(root);
        var sourceFiles = files.Where(RepositoryPath.IsCSharpSource).Take(options.MaxSourceFiles).ToList();

        var solutions = await parseAllAsync(
            files.Where(RepositoryPath.IsSolution),
            path => solutionParser.ParseAsync(root, path, cancellationToken));

        var projects = await parseAllAsync(
            files.Where(RepositoryPath.IsProject),
            path => projectParser.ParseAsync(root, path, cancellationToken));

        return new(
            root,
            solutions,
            projects,
            sourceTreeAnalyzer.Analyze(files),
            await GitAnalyzer.AnalyzeAsync(root, cancellationToken),
            await CodeAnalyzer.AnalyzeAsync(root, sourceFiles, cancellationToken));
    }

    private static async Task<IReadOnlyList<T>> parseAllAsync<T>(IEnumerable<string> paths, Func<string, Task<T>> parse)
    {
        List<T> results = [];

        foreach (var path in paths)
        {
            results.Add(await parse(path));
        }

        return results;
    }
}
