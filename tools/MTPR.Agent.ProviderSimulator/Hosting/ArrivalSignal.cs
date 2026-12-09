namespace MTPR.Agent.ProviderSimulator.Hosting;

/// <summary>
/// Lets a responder wait for the next request without asking again and again.
/// </summary>
internal sealed class ArrivalSignal
{
    private TaskCompletionSource current = create();

    /// <summary>
    /// Gets a task that completes when the next request arrives. A caller takes it before it looks for a waiting request,
    /// so that a request that arrives in between is not missed.
    /// </summary>
    public Task Next => Volatile.Read(ref current).Task;

    /// <summary>
    /// Tells everybody who waits that a request arrived.
    /// </summary>
    public void Raise() => Interlocked.Exchange(ref current, create()).SetResult();

    private static TaskCompletionSource create() => new(TaskCreationOptions.RunContinuationsAsynchronously);
}
