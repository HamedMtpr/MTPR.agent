using MTPR.Agent.Core.Abstractions.Extensions;
using MTPR.Agent.Core.Abstractions.Knowledge;
using MTPR.Agent.Core.Models.Extensions;

namespace MTPR.Agent.Core.Knowledge;

/// <summary>
/// Retrieves the documentation that matches the task and adds it to the instructions of a run.
/// </summary>
internal sealed class RetrievedKnowledgeContextProvider(IDocumentationIndex documentation, int maxSections) : IContextProvider
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<ContextSection>> GetContextAsync(ContextRequest request, CancellationToken cancellationToken) =>
    [
        .. (await documentation.SearchAsync(request.TaskDescription, maxSections, cancellationToken))
            .Select(section => new ContextSection($"Documentation: {section.Path} > {section.Title}", section.Content))
    ];
}
