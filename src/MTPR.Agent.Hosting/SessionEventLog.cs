using System.Runtime.CompilerServices;

namespace MTPR.Agent.Hosting;

/// <summary>
/// The events of a session, numbered in the order in which they happened. The log keeps every event while its session is open,
/// so a reader can start after any number and miss nothing. When the session is closed, the log is complete: a reader gets
/// the events that it has not read yet, and then its reading ends.
/// </summary>
/// <param name="timeProvider">The clock that dates the events.</param>
internal sealed class SessionEventLog(TimeProvider timeProvider)
{
    private readonly Lock gate = new();
    private readonly List<SessionEvent> events = [];
    private TaskCompletionSource added = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private bool complete;

    /// <summary>
    /// Gets the number of the last event; 0 before the first.
    /// </summary>
    public long LastSequence
    {
        get
        {
            lock (gate)
            {
                return events.Count;
            }
        }
    }

    /// <summary>
    /// Adds an event.
    /// </summary>
    /// <typeparam name="T">The type of the event.</typeparam>
    /// <param name="create">Creates the event from its number and its time.</param>
    /// <returns>The event.</returns>
    public T Append<T>(Func<long, DateTimeOffset, T> create)
        where T : SessionEvent
    {
        T created;
        TaskCompletionSource readers;

        lock (gate)
        {
            created = create(events.Count + 1, timeProvider.GetUtcNow());
            events.Add(created);
            readers = added;
            added = new(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        readers.SetResult();

        return created;
    }

    /// <summary>
    /// Completes the log: no event follows, and the readers end after the last event.
    /// </summary>
    public void Complete()
    {
        TaskCompletionSource readers;

        lock (gate)
        {
            complete = true;
            readers = added;
            added = new(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        readers.SetResult();
    }

    /// <summary>
    /// Gets the events after a number.
    /// </summary>
    /// <param name="sequence">The number of the last event that the reader has; 0 for all events.</param>
    /// <returns>The events, in their order.</returns>
    public IReadOnlyList<SessionEvent> After(long sequence)
    {
        lock (gate)
        {
            return slice(sequence);
        }
    }

    /// <summary>
    /// Reads the events after a number, and then every event as it happens, until the log is complete or the reading is cancelled.
    /// </summary>
    /// <param name="sequence">The number of the last event that the reader has; 0 for all events.</param>
    /// <param name="cancellationToken">Ends the reading.</param>
    /// <returns>The events, in their order.</returns>
    public async IAsyncEnumerable<SessionEvent> ReadAsync(long sequence, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var last = sequence;

        while (true)
        {
            List<SessionEvent> next;
            Task more;
            bool ended;

            lock (gate)
            {
                next = slice(last);
                more = added.Task;
                ended = complete;
            }

            foreach (var item in next)
            {
                last = item.Sequence;

                yield return item;
            }

            if (ended)
            {
                yield break;
            }

            if (next.Count == 0)
            {
                await more.WaitAsync(cancellationToken);
            }
        }
    }

    private List<SessionEvent> slice(long sequence)
    {
        var start = (int)Math.Clamp(sequence, 0, events.Count);

        return events.GetRange(start, events.Count - start);
    }
}
