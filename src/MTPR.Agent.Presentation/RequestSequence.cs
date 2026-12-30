namespace MTPR.Agent.Presentation;

/// <summary>
/// Sends the requests that depend on each other one after the other, in the order in which the user asked for them: the reading and the
/// changing of the settings, and the messages, whose runs work with the settings. A message that is sent right after a change waits until
/// the service has the change, and it is not sent when the service did not take it, or did not confirm it. Its run could otherwise work with
/// settings that the user replaced already, such as a permission that was taken back.
/// What must not wait, such as the stop of a run and the answer to a request for approval, is sent without it. All parts of the application
/// that work with the same connection share one sequence, which belongs to the thread of the user interface.
/// </summary>
public sealed class RequestSequence
{
    private Task last = Task.CompletedTask;

    // Why the service did not take a change that the next message relies on.
    private string? refusal;

    /// <summary>
    /// Reads something from the service, after everything that was asked for before.
    /// </summary>
    /// <param name="read">Sends the requests.</param>
    /// <returns>A task that completes with the requests.</returns>
    public Task ReadAsync(Func<Task> read)
    {
        ArgumentNullException.ThrowIfNull(read);

        return appendAsync(read);
    }

    /// <summary>
    /// Changes something in the service, after everything that was asked for before.
    /// </summary>
    /// <param name="change">Sends the requests. It returns why the service did not take the change, or <see langword="null"/> when it did.</param>
    /// <returns>Whether the service took the change.</returns>
    public async Task<bool> ChangeAsync(Func<Task<string?>> change)
    {
        ArgumentNullException.ThrowIfNull(change);

        // Nobody knows what the service has when a change does not come to its end, so that counts as refused.
        string? problem = "The change did not come to its end.";

        await appendAsync(async () =>
        {
            try
            {
                problem = await change();
            }
            finally
            {
                refusal ??= problem;
            }
        });

        return problem is null;
    }

    /// <summary>
    /// Starts a run, after everything that was asked for before.
    /// </summary>
    /// <param name="start">
    /// Sends the request. It receives why the service did not take a change that was asked for before, and starts no run then;
    /// <see langword="null"/> when it took them all. A refusal that the user could read before asking for the run, because nothing was on its
    /// way any more, does not count.
    /// </param>
    /// <returns>A task that completes with the request.</returns>
    public Task StartRunAsync(Func<string?, Task> start)
    {
        ArgumentNullException.ThrowIfNull(start);

        return appendAsync(() =>
        {
            var reason = refusal;

            refusal = null;

            return start(reason);
        });
    }

    private Task appendAsync(Func<Task> request)
    {
        if (last.IsCompleted)
        {
            refusal = null;
        }

        last = sendAsync(last, request);

        return last;
    }

    private static async Task sendAsync(Task before, Func<Task> request)
    {
        // A request that fails is the matter of the one who asked for it, and the next one is sent all the same.
        await before.ConfigureAwait(ConfigureAwaitOptions.ContinueOnCapturedContext | ConfigureAwaitOptions.SuppressThrowing);
        await request();
    }
}
