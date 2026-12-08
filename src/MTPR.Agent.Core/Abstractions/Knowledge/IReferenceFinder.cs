using MTPR.Agent.Core.Models.Knowledge;

namespace MTPR.Agent.Core.Abstractions.Knowledge;

/// <summary>
/// Finds the places where a name is declared and used in the code of a workspace.
/// A host can replace the built-in finder, for example by one that resolves the names with a compiler.
/// </summary>
public interface IReferenceFinder
{
    /// <summary>
    /// Finds every place where the name occurs as an identifier in the code as it is now.
    /// </summary>
    /// <param name="name">The name of a type or a member, without a namespace or a containing type.</param>
    /// <param name="cancellationToken">Token used to cancel the search.</param>
    /// <returns>The places and the number of files that were not searched.</returns>
    Task<ReferenceSearchResult> FindAsync(string name, CancellationToken cancellationToken);
}
