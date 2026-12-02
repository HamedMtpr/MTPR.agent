namespace MTPR.Agent.Core.Abstractions.Coding;

/// <summary>
/// Evaluates the compile items of a project target.
/// </summary>
public interface ICompiledSourceEvaluator
{
    /// <summary>
    /// Returns workspace-relative compile items, or null when evaluation cannot be trusted.
    /// </summary>
    Task<IReadOnlySet<string>?> EvaluateAsync(string workspaceRoot,
        string project,
        CancellationToken cancellationToken);
}
