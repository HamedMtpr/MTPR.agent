using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Models;

namespace MTPR.Agent.Service.Tests.TestDoubles;

/// <summary>
/// Answers the agent with a script: a text that the model returns, a failure of the call, or a step that holds the answer until the run
/// is stopped. It keeps the requests that it was sent.
/// </summary>
public sealed class ScriptedModel(params object[] steps) : ILanguageModel
{
    private readonly Queue<object> queue = new(steps);

    public static Func<CancellationToken, Task<LanguageModelResponse>> Forever { get; } =
        async cancellationToken =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);

            throw new InvalidOperationException("A delay without end ended.");
        };

    public List<LanguageModelRequest> Requests { get; } = [];

    public static string ToolCall(string name, string arguments) => $"```tool_call\n{{\"name\":\"{name}\",\"arguments\":{arguments}}}\n```";

    public Task<LanguageModelResponse> CompleteAsync(LanguageModelRequest request, CancellationToken cancellationToken)
    {
        Requests.Add(request);

        return queue.Dequeue() switch
        {
            Func<CancellationToken, Task<LanguageModelResponse>> step => step(cancellationToken),
            Exception failure => Task.FromException<LanguageModelResponse>(failure),
            var text => Task.FromResult(new LanguageModelResponse((string)text, FinishReason.Stop, new TokenUsage(10, 5))),
        };
    }

    public IAsyncEnumerable<LanguageModelChunk> StreamAsync(LanguageModelRequest request, CancellationToken cancellationToken) =>
        throw new NotSupportedException("The agent of the tests asks for complete answers.");
}
