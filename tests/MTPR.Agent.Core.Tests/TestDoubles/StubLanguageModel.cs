using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Models;

namespace MTPR.Agent.Core.Tests.TestDoubles;

public sealed class StubLanguageModel(params LanguageModelResponse[] responses) : ILanguageModel
{
    private readonly Queue<LanguageModelResponse> _responses = new(responses);

    public int RequestCount { get; private set; }

    public Task<LanguageModelResponse> CompleteAsync(
        LanguageModelRequest request,
        CancellationToken cancellationToken)
    {
        RequestCount++;

        return Task.FromResult(_responses.Dequeue());
    }

    public IAsyncEnumerable<LanguageModelChunk> StreamAsync(
        LanguageModelRequest request,
        CancellationToken cancellationToken) =>
        throw new NotSupportedException();
}
