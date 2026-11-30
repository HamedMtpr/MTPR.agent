namespace MTPR.Agent.Core.Abstractions.Repositories;

/// <summary>
/// Lists the files of a repository.
/// </summary>
public interface IRepositoryScanner
{
    /// <summary>
    /// Lists all files below a directory, skipping build output and tool directories.
    /// </summary>
    /// <param name="root">The absolute repository root.</param>
    /// <returns>The file paths relative to the root, using '/' separators, in ordinal order.</returns>
    IReadOnlyList<string> Scan(string root);
}
