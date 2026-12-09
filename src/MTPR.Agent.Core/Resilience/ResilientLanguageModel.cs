using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Monitoring;
using MTPR.Agent.Core.Options;

namespace MTPR.Agent.Core.Resilience;

/// <summary>
/// Tries a model call again when it failed for a reason that can pass: the wait doubles with every attempt,
/// and a provider that says how long to wait is given that time. A failure that will happen again is passed on at once.
/// </summary>
internal sealed class ResilientLanguageModel(ILanguageModel inner, RetryOptions options, RunMonitor monitor) : ILanguageModel
{
    /// <inheritdoc />
    public async Task<LanguageModelResponse> CompleteAsync(LanguageModelRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await inner.CompleteAsync(request, cancellationToken);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested && waitAfter(exception, attempt) is { } delay)
            {
                monitor.ModelRetried(request.Model, attempt, delay, describe(exception));
                await Task.Delay(delay, monitor.TimeProvider, cancellationToken);
            }
            catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
            {
                // Nobody cancelled the run, so the provider or the connection gave up. That is a failed call, not a cancelled run.
                throw new LanguageModelException("The language model call did not finish in time.", exception);
            }
        }
    }

    /// <inheritdoc />
    /// <remarks>A stream is not started again: what was already received cannot be taken back.</remarks>
    public IAsyncEnumerable<LanguageModelChunk> StreamAsync(LanguageModelRequest request, CancellationToken cancellationToken) =>
        inner.StreamAsync(request, cancellationToken);

    /// <returns>How long to wait before the next attempt, or <see langword="null"/> when the call is not tried again.</returns>
    private TimeSpan? waitAfter(Exception exception, int attempt)
    {
        if (attempt >= options.MaxAttempts || !TransientFailure.IsTransient(exception))
        {
            return null;
        }

        if (exception is LanguageModelException { RetryAfter: { } asked })
        {
            // A provider that asks for more patience than the host has would only fail again when it is asked earlier.
            return asked <= options.MaxDelay ? asked : null;
        }

        return options.DelayAfter(attempt);
    }

    private static string describe(Exception exception) =>
        exception is OperationCanceledException ? "The call did not finish in time." : exception.Message;
}
