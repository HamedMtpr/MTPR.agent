using System.Runtime.CompilerServices;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models;

namespace MTPR.Agent.Core.Monitoring;

/// <summary>
/// Counts every model call of a runner: the call is refused when a limit is used up, and its tokens, its price and its duration are recorded.
/// It sees the calls of every part of the agent that uses the model, not only the calls of the loop.
/// </summary>
internal sealed class MeteredLanguageModel(ILanguageModel inner, RunMonitor monitor) : ILanguageModel
{
    /// <inheritdoc />
    /// <exception cref="ResourceLimitException">A limit of the runner is used up.</exception>
    /// <exception cref="IOException">The audit log lacks an entry of the runner, or does not take the one of this call.</exception>
    public async Task<LanguageModelResponse> CompleteAsync(LanguageModelRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        monitor.EnsureModelCallAllowed();

        var started = monitor.TimeProvider.GetTimestamp();
        LanguageModelResponse response;

        try
        {
            response = await inner.CompleteAsync(request, cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            monitor.ModelFailed(request.Model, exception.Message, monitor.TimeProvider.GetElapsedTime(started));

            throw;
        }

        monitor.ModelCalled(
            request.Model,
            response.Usage ?? UsageEstimator.Estimate(request, UsageEstimator.CharactersOf(response)),
            response.Usage is null,
            monitor.TimeProvider.GetElapsedTime(started),
            request.Purpose);

        return response;
    }

    /// <inheritdoc />
    /// <exception cref="ResourceLimitException">A limit of the runner is used up.</exception>
    /// <exception cref="IOException">The audit log lacks an entry of the runner, or does not take the one of this call.</exception>
    /// <remarks>A stream reports no usage, so its tokens are estimated from the length of the text.</remarks>
    public async IAsyncEnumerable<LanguageModelChunk> StreamAsync(
        LanguageModelRequest request,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        monitor.EnsureModelCallAllowed();

        var started = monitor.TimeProvider.GetTimestamp();
        var characters = 0;

        await foreach (var chunk in inner.StreamAsync(request, cancellationToken))
        {
            characters += UsageEstimator.CharactersOf(chunk);

            yield return chunk;
        }

        monitor.ModelCalled(
            request.Model,
            UsageEstimator.Estimate(request, characters),
            estimated: true,
            monitor.TimeProvider.GetElapsedTime(started),
            request.Purpose);
    }
}
