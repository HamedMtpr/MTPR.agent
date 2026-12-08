using MTPR.Agent.Core.Models.Knowledge;

namespace MTPR.Agent.Core.Abstractions.Knowledge;

/// <summary>
/// Retrieves the sections of the documentation that are relevant for a question.
/// A host can replace the built-in index, for example by one that searches an external knowledge base.
/// </summary>
public interface IDocumentationIndex
{
    /// <summary>
    /// Finds the sections that match a question best.
    /// </summary>
    /// <param name="query">The question or the search words.</param>
    /// <param name="limit">The upper bound on returned sections.</param>
    /// <param name="cancellationToken">Token used to cancel the call.</param>
    /// <returns>The matching sections, the most relevant first. Sections without a match are not returned.</returns>
    Task<IReadOnlyList<DocumentSection>> SearchAsync(string query, int limit, CancellationToken cancellationToken);
}
