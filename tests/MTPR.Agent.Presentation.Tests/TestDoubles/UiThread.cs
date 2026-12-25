using System.Collections.Concurrent;

namespace MTPR.Agent.Presentation.Tests.TestDoubles;

/// <summary>
/// Runs a test as a user interface runs its code: on one thread, to which everything that the test waits for comes back. The view models
/// change what they show without locks, as they do behind the views of the application, and a test reads it between two changes.
/// </summary>
public static class UiThread
{
    /// <summary>
    /// Runs a test on a thread of its own, and waits there for everything that the test waits for.
    /// </summary>
    /// <param name="test">The test.</param>
    /// <returns>A task that completes when the test ended, and that fails as the test failed.</returns>
    public static Task RunAsync(Func<Task> test)
    {
        TaskCompletionSource finished = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Thread thread = new(() => run(test, finished)) { IsBackground = true, Name = "user interface of a test" };

        thread.Start();

        return finished.Task;
    }

    private static void run(Func<Task> test, TaskCompletionSource finished)
    {
        using Pump pump = new();

        SynchronizationContext.SetSynchronizationContext(pump);

        Task running;

        try
        {
            running = test();
        }
        catch (Exception exception)
        {
            finished.SetException(exception);

            return;
        }

        running.ContinueWith(_ => pump.Complete(), CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);

        if (pump.Run() is { } failure)
        {
            finished.SetException(failure);
        }
        else if (running.IsFaulted)
        {
            finished.SetException(running.Exception.InnerExceptions);
        }
        else if (running.IsCanceled)
        {
            finished.SetCanceled();
        }
        else
        {
            finished.SetResult();
        }
    }

    private sealed class Pump : SynchronizationContext, IDisposable
    {
        private readonly BlockingCollection<(SendOrPostCallback Callback, object? State)> work = [];

        public override void Post(SendOrPostCallback d, object? state)
        {
            try
            {
                work.Add((d, state));
            }
            catch (InvalidOperationException)
            {
                // The test ended. What still comes back belongs to nothing that the test waits for.
            }
        }

        public override void Send(SendOrPostCallback d, object? state) => throw new NotSupportedException("The user interface of a test is not called from another thread.");

        public void Complete() => work.CompleteAdding();

        /// <returns>What a piece of work threw that nobody waited for, or <see langword="null"/>.</returns>
        public Exception? Run()
        {
            Exception? failure = null;

            foreach (var (callback, state) in work.GetConsumingEnumerable())
            {
                try
                {
                    callback(state);
                }
                catch (Exception exception)
                {
                    failure ??= exception;
                }
            }

            return failure;
        }

        public void Dispose() => work.Dispose();
    }
}
