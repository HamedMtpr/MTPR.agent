using MTPR.Agent.Core.Models.Coding;

namespace MTPR.Agent.Core.Abstractions.Coding;

/// <summary>
/// Decides whether a coding task may be declared complete.
/// </summary>
public interface ICompletionCriteria
{
    /// <summary>
    /// Lists the conditions the session does not meet yet.
    /// </summary>
    /// <param name="session">The session to evaluate.</param>
    /// <param name="cancellationToken">Token used to cancel the evaluation.</param>
    /// <returns>An empty list when the task may be completed.</returns>
    Task<IReadOnlyList<string>> GetUnmetAsync(CodingSession session, CancellationToken cancellationToken);
}
