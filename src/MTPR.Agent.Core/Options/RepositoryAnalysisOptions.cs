namespace MTPR.Agent.Core.Options;

/// <summary>
/// Settings that control a repository analysis.
/// </summary>
public sealed class RepositoryAnalysisOptions
{
    /// <summary>
    /// Default upper bound on C# files parsed with Roslyn.
    /// </summary>
    public const int DefaultMaxSourceFiles = 500;

    /// <summary>
    /// Gets the upper bound on C# files parsed with Roslyn.
    /// </summary>
    public int MaxSourceFiles { get; }

    /// <summary>
    /// Initializes the options.
    /// </summary>
    /// <param name="maxSourceFiles">Upper bound on C# files parsed with Roslyn.</param>
    public RepositoryAnalysisOptions(int maxSourceFiles = DefaultMaxSourceFiles)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxSourceFiles);

        MaxSourceFiles = maxSourceFiles;
    }
}
