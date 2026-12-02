using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Models;

namespace MTPR.Agent.Core.Tests.TestDoubles;

public sealed class StubLanguageModel(params LanguageModelResponse[] responses) : ILanguageModel
{
    private readonly Queue<LanguageModelResponse> queue = new(responses);

    public int RequestCount { get; private set; }

    public List<IReadOnlyList<ChatMessage>> Conversations { get; } = [];

    public Task<LanguageModelResponse> CompleteAsync(
        LanguageModelRequest request,
        CancellationToken cancellationToken)
    {
        RequestCount++;
        Conversations.Add(request.Messages.ToArray());

        return Task.FromResult(queue.Dequeue());
    }

    public IAsyncEnumerable<LanguageModelChunk> StreamAsync(
        LanguageModelRequest request,
        CancellationToken cancellationToken) =>
        throw new NotSupportedException();
}
