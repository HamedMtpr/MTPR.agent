using System.Globalization;
using MTPR.Agent.Core.Exceptions;

namespace MTPR.Agent.Core.Extensions;

/// <summary>
/// Calls into extension code without letting it block the agent: the call runs on another thread,
/// and the caller stops waiting when the time limit passes or the caller cancels.
/// The action receives a token that is cancelled in both cases. A call that the caller stopped waiting for is not stopped;
/// it ends only when the extension honours that token.
/// </summary>
internal static class ExtensionInvoker
{
    public static async Task<T> InvokeAsync<T>(
        Func<CancellationToken, Task<T>> action,
        TimeSpan timeout,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var timeoutSource = new CancellationTokenSource(timeout, timeProvider);
        using var source = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutSource.Token);
        var token = source.Token;

        try
        {
            return await Task.Run(() => start(action, token), CancellationToken.None).WaitAsync(token);
        }
        catch (OperationCanceledException) when (timeoutSource.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            throw new ExtensionTimeoutException(
                $"The extension did not respond within {timeout.TotalSeconds.ToString("0.###", CultureInfo.InvariantCulture)} seconds.");
        }
    }

    public static Task InvokeAsync(
        Func<CancellationToken, Task> action,
        TimeSpan timeout,
        TimeProvider timeProvider,
        CancellationToken cancellationToken) =>
        InvokeAsync(
            async token =>
            {
                await start(action, token);

                return true;
            },
            timeout,
            timeProvider,
            cancellationToken);

    private static TTask start<TTask>(Func<CancellationToken, TTask> action, CancellationToken cancellationToken)
        where TTask : Task =>
        action(cancellationToken) ?? throw new InvalidOperationException("The extension returned no task.");
}
