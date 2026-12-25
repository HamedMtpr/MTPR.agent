using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Models;

namespace MTPR.Agent.Hosting.Tests.TestDoubles;

/// <summary>
/// Answers the agent with a script: a text that the model returns, or a step that holds the answer until the test releases it.
/// </summary>
public sealed class ScriptedModel(params object[] steps) : ILanguageModel
{
    private readonly Queue<object> queue = new(steps);

    public int Calls => Requests.Count;

    /// <summary>
    /// Gets what the agent asked the model, the first request first.
    /// </summary>
    public List<LanguageModelRequest> Requests { get; } = [];

    /// <summary>
    /// Gets a step that waits until the run is cancelled, so that a test finds the run working.
    /// </summary>
    public static Func<CancellationToken, Task<LanguageModelResponse>> Forever { get; } =
        async cancellationToken =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);

            throw new InvalidOperationException("A delay without end ended.");
        };

    public static string ToolCall(string name, string arguments) => $"```tool_call\n{{\"name\":\"{name}\",\"arguments\":{arguments}}}\n```";

    public Task<LanguageModelResponse> CompleteAsync(LanguageModelRequest request, CancellationToken cancellationToken)
    {
        Requests.Add(request);

        return queue.Dequeue() switch
        {
            Func<CancellationToken, Task<LanguageModelResponse>> step => step(cancellationToken),
            var text => Task.FromResult(new LanguageModelResponse((string)text, FinishReason.Stop, new TokenUsage(10, 5))),
        };
    }

    public IAsyncEnumerable<LanguageModelChunk> StreamAsync(LanguageModelRequest request, CancellationToken cancellationToken) =>
        throw new NotSupportedException("The agent of the tests asks for complete answers.");
}
