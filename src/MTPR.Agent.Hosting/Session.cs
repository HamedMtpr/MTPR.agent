using System.Globalization;
using MTPR.Agent.Core.Abstractions;

namespace MTPR.Agent.Hosting;

/// <summary>
/// A workspace that a host opened for a user: it runs tasks one after the other, numbers what happens in its runs as events,
/// and keeps those events while it is open. A client that lost its connection reads the events that it missed.
/// </summary>
public sealed class Session
{
    private readonly Lock gate = new();
    private readonly List<SessionRun> runs = [];
    private readonly SessionOptions options;
    private readonly SessionHostOptions hostOptions;
    private readonly SessionEventLog log;
    private SessionRun? active;
    private bool closed;

    internal Session(string id, string workspace, SessionOptions options, SessionHostOptions hostOptions)
    {
        Id = id;
        Workspace = workspace;
        this.options = options;
        this.hostOptions = hostOptions;
        log = new(hostOptions.TimeProvider);
    }

    /// <summary>
    /// Gets the identifier of the session, unique in its host.
    /// </summary>
    public string Id { get; }

    /// <summary>
    /// Gets the full path of the workspace.
    /// </summary>
    public string Workspace { get; }

    /// <summary>
    /// Gets the run that works now; <see langword="null"/> when none does.
    /// </summary>
    public SessionRun? ActiveRun
    {
        get
        {
            lock (gate)
            {
                return active;
            }
        }
    }

    /// <summary>
    /// Gets the runs of the session, the first one first.
    /// </summary>
    public IReadOnlyList<SessionRun> Runs
    {
        get
        {
            lock (gate)
            {
                return [.. runs];
            }
        }
    }

    /// <summary>
    /// Gets the number of the last event of the session; 0 before the first.
    /// </summary>
    public long LastSequence => log.LastSequence;

    /// <summary>
    /// Finds a run of the session.
    /// </summary>
    /// <param name="id">The identifier of the run.</param>
    /// <returns>The run, or <see langword="null"/> when the session has none with the identifier.</returns>
    public SessionRun? FindRun(string id)
    {
        lock (gate)
        {
            return runs.Find(run => run.Id == id);
        }
    }

    /// <summary>
    /// Starts a run. The run works apart from the caller; its events tell what it does, and <see cref="SessionRun.Completion"/> how it ended.
    /// </summary>
    /// <param name="task">What the run works on.</param>
    /// <param name="model">The model that answers the agent; <see langword="null"/> for a workflow, which calls no model.</param>
    /// <param name="client">The client that starts the run; the audit log records it.</param>
    /// <returns>The run.</returns>
    /// <exception cref="HostingException">The session is closed or runs a task already, it keeps no checkpoints for an engineering task,
    /// or the settings of the run cannot be used.</exception>
    public SessionRun Start(SessionTask task, ILanguageModel? model, string client)
    {
        ArgumentNullException.ThrowIfNull(task);
        ArgumentException.ThrowIfNullOrWhiteSpace(client);

        if (task.Kind != SessionTaskKind.Workflow)
        {
            ArgumentNullException.ThrowIfNull(model);
        }

        // A workflow keeps no checkpoint, and the protocol of the service offers none: for a client the session runs coding tasks only.
        if (task.Kind is SessionTaskKind.Engineering or SessionTaskKind.Continuation && options.CheckpointDirectory is null)
        {
            throw new HostingException($"The session '{Id}' keeps no checkpoints, so it runs coding tasks only.");
        }

        SessionRun run;

        lock (gate)
        {
            if (closed)
            {
                throw new HostingException(HostingProblem.Conflict, $"The session '{Id}' is closed.");
            }

            if (active is { } busy)
            {
                throw new HostingException(HostingProblem.Conflict, $"The session '{Id}' runs '{busy.Id}'. A session runs one task at a time.");
            }

            run = SessionRun.Create(this, string.Create(CultureInfo.InvariantCulture, $"run-{runs.Count + 1}"), task, model, client, options, hostOptions, log);
            runs.Add(run);
            active = run;
        }

        run.Begin();

        return run;
    }

    /// <summary>
    /// Gets the events after a number.
    /// </summary>
    /// <param name="sequence">The number of the last event that the caller has; 0 for all events.</param>
    /// <returns>The events, in their order.</returns>
    public IReadOnlyList<SessionEvent> EventsAfter(long sequence) => log.After(sequence);

    /// <summary>
    /// Reads the events after a number, and then every event as it happens. The reading ends after the last event of a session
    /// that was closed, or when it is cancelled.
    /// </summary>
    /// <param name="sequence">The number of the last event that the reader has; 0 for all events.</param>
    /// <param name="cancellationToken">Ends the reading.</param>
    /// <returns>The events, in their order.</returns>
    public IAsyncEnumerable<SessionEvent> ReadEventsAsync(long sequence, CancellationToken cancellationToken) => log.ReadAsync(sequence, cancellationToken);

    /// <summary>
    /// Takes note that the active run ended, so that the next one can start, and publishes its end.
    /// </summary>
    /// <param name="publish">Adds the end of the run to the events.</param>
    internal void Ended(Action publish)
    {
        // Both happen at once for whoever closes the session: either the run still works and is waited for, or its end is among the events
        // already, so the readers get it before their reading ends.
        lock (gate)
        {
            active = null;
            publish();
        }
    }

    /// <summary>
    /// Closes the session: it starts no run any more, the run that works is stopped and waited for, and the readers of its events
    /// end after the end of that run.
    /// </summary>
    internal async Task CloseAsync()
    {
        SessionRun? running;

        lock (gate)
        {
            closed = true;
            running = active;
        }

        if (running is not null)
        {
            running.Stop();
            await running.Completion;
        }

        log.Complete();
    }
}
