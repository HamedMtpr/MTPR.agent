using MTPR.Agent.Core.Abstractions.Repositories;
using MTPR.Agent.Core.Models.Repositories;

namespace MTPR.Agent.Core.Analyzers;

/// <summary>
/// Counts files by extension and by top-level directory.
/// </summary>
public sealed class SourceTreeAnalyzer : ISourceTreeAnalyzer
{
    private const string noExtension = "(none)";

    private const string rootDirectory = "(root)";

    /// <inheritdoc />
    public SourceTreeInfo Analyze(IReadOnlyList<string> files) =>
        new(files.Count, count(files, extensionOf), count(files, directoryOf));

    private static Dictionary<string, int> count(IReadOnlyList<string> files, Func<string, string> keyOf) =>
        files.
            GroupBy(keyOf).
            OrderBy(group => group.Key, StringComparer.Ordinal).
            ToDictionary(group => group.Key, group => group.Count());

    private static string extensionOf(string file)
    {
        var extension = Path.GetExtension(file).ToLowerInvariant();

        return extension.Length == 0 ? noExtension : extension;
    }

    private static string directoryOf(string file)
    {
        var index = file.IndexOf('/');

        return index < 0 ? rootDirectory : file[..index];
    }
}
