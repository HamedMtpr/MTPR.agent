using MTPR.Agent.Core.Models.Knowledge;

namespace MTPR.Agent.Core.Abstractions.Knowledge;

/// <summary>
/// Knows the types and members that the source files of a workspace declare.
/// </summary>
public interface ISymbolIndex
{
    /// <summary>
    /// Returns the declarations of the workspace as they are now. Files that changed since the last call are read again.
    /// </summary>
    /// <param name="cancellationToken">Token used to cancel the call.</param>
    /// <returns>The indexed files with their declarations.</returns>
    Task<SymbolIndexSnapshot> GetSnapshotAsync(CancellationToken cancellationToken);
}
