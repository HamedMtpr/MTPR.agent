using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Models;

namespace MTPR.Agent.Core.Tests.TestDoubles;

/// <summary>
/// Answers every call with the next step of a test: a response, or an exception that the call throws.
/// </summary>
public sealed class SequencedLanguageModel(params object[] steps) : ILanguageModel
{
    private readonly Queue<object> queue = new(steps);

    public int Calls { get; private set; }

    public List<LanguageModelRequest> Requests { get; } = [];

    public Task<LanguageModelResponse> CompleteAsync(LanguageModelRequest request, CancellationToken cancellationToken)
    {
        Calls++;
        Requests.Add(request);

        return queue.Dequeue() switch
        {
            Exception exception => Task.FromException<LanguageModelResponse>(exception),
            Func<CancellationToken, Task<LanguageModelResponse>> answer => answer(cancellationToken),
            var response => Task.FromResult((LanguageModelResponse)response)
        };
    }

    public async IAsyncEnumerable<LanguageModelChunk> StreamAsync(
        LanguageModelRequest request,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        Calls++;
        Requests.Add(request);

        foreach (var chunk in (IEnumerable<LanguageModelChunk>)queue.Dequeue())
        {
            await Task.Yield();

            yield return chunk;
        }
    }
}
