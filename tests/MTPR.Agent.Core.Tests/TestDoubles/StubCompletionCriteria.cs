using MTPR.Agent.Core.Abstractions.Coding;
using MTPR.Agent.Core.Models.Coding;

namespace MTPR.Agent.Core.Tests.TestDoubles;

public sealed class StubCompletionCriteria : ICompletionCriteria
{
    public Task<IReadOnlyList<string>> GetUnmetAsync(CodingSession session, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<string>>([]);
}
