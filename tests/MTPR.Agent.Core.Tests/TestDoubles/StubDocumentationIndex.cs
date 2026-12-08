using MTPR.Agent.Core.Abstractions.Knowledge;
using MTPR.Agent.Core.Models.Knowledge;

namespace MTPR.Agent.Core.Tests.TestDoubles;

public sealed class StubDocumentationIndex(params DocumentSection[] sections) : IDocumentationIndex
{
    public List<(string Query, int Limit)> Searches { get; } = [];

    public Task<IReadOnlyList<DocumentSection>> SearchAsync(string query, int limit, CancellationToken cancellationToken)
    {
        Searches.Add((query, limit));

        return Task.FromResult<IReadOnlyList<DocumentSection>>([.. sections.Take(limit)]);
    }
}
