using MTPR.Agent.Core.Abstractions.Extensions;

namespace MTPR.Agent.Core.Tests.TestDoubles;

public sealed class StubLoadedExtension(IAgentExtension extension, Exception? disposeFailure = null) : ILoadedExtension
{
    public IAgentExtension Extension { get; } = extension;

    public int DisposeCount { get; private set; }

    public void Dispose()
    {
        DisposeCount++;

        if (disposeFailure is not null)
        {
            throw disposeFailure;
        }
    }
}
