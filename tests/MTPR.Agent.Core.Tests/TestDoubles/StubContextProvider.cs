using MTPR.Agent.Core.Abstractions.Extensions;
using MTPR.Agent.Core.Models.Extensions;

namespace MTPR.Agent.Core.Tests.TestDoubles;

public sealed class StubContextProvider(Func<ContextRequest, CancellationToken, Task<IReadOnlyList<ContextSection>>> provide)
    : IContextProvider
{
    public StubContextProvider(params ContextSection[] sections)
        : this((_, _) => Task.FromResult<IReadOnlyList<ContextSection>>(sections))
    {
    }

    public List<ContextRequest> Requests { get; } = [];

    public Task<IReadOnlyList<ContextSection>> GetContextAsync(ContextRequest request, CancellationToken cancellationToken)
    {
        Requests.Add(request);

        return provide(request, cancellationToken);
    }
}
