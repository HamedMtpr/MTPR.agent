using MTPR.Agent.Client;

namespace MTPR.Agent.Presentation.Chat;

/// <summary>
/// The session that the chat follows, and the run that works in it now, which decides what the user can do. The service says which one works
/// when the chat begins to follow the session, so that is known before the first event comes. The events tell everything since the session was
/// opened, so many of them can be history: a run that ended before the chat came does not work again when its start is told afterwards.
/// </summary>
internal sealed class FollowedSession
{
    private readonly SessionInfo description;

    // The runs that ended, as the service or an event said. Nothing that comes later about one of them lets it work again.
    private readonly HashSet<string> ended;

    // The run that the user stopped. It works until the agent comes to its next step.
    private string? stopped;
    private bool sending;

    /// <summary>
    /// Begins to follow a session.
    /// </summary>
    /// <param name="description">The session, as the service described it a moment before.</param>
    public FollowedSession(SessionInfo description)
    {
        this.description = description;
        ended = [.. description.Runs.Where(run => run.Result is not null).Select(run => run.Id)];
        ActiveRun = description.ActiveRun;
    }

    /// <summary>
    /// Gets the identifier of the session.
    /// </summary>
    public string Id => description.Id;

    /// <summary>
    /// Gets the run that works now; <see langword="null"/> when none does, and when the chat left the session.
    /// </summary>
    public string? ActiveRun { get; private set; }

    /// <summary>
    /// Gets a value indicating whether a run works, or is about to, because a message is on its way.
    /// </summary>
    public bool IsRunning => sending || ActiveRun is not null;

    /// <summary>
    /// Gets a value indicating whether the user stopped the run that works now.
    /// </summary>
    public bool IsStopping => ActiveRun is not null && ActiveRun == stopped;

    /// <summary>
    /// Gets a value indicating whether the chat left the session. Its last events can still come then, and they change nothing any more.
    /// </summary>
    public bool IsLeft { get; private set; }

    /// <summary>
    /// Takes note that a message is on its way. It counts as a run that works until the service answered it, whatever the events tell meanwhile.
    /// </summary>
    public void Send() => sending = true;

    /// <summary>
    /// Takes note of the answer to the message.
    /// </summary>
    /// <param name="started">The run that the service started for it; <see langword="null"/> when it started none.</param>
    public void Receive(string? started)
    {
        sending = false;

        // The service starts a run only when no other one works, so this one replaces what the events told so far. They can also be faster than
        // the answer, and have told already that the run ended.
        if (started is not null && canWork(started))
        {
            ActiveRun = started;
        }
    }

    /// <summary>
    /// Takes note of the event of a run that started.
    /// </summary>
    /// <param name="run">The run.</param>
    public void Begin(string run)
    {
        // The end of a run comes before the start of the next one. While a run works, the start of another one is therefore history: the events
        // did not come as far yet as what the service said itself.
        if (canWork(run))
        {
            ActiveRun ??= run;
        }
    }

    /// <summary>
    /// Takes note of the event of a run that ended.
    /// </summary>
    /// <param name="run">The run.</param>
    /// <returns><see langword="true"/> when it is the run that worked until now, and <see langword="false"/> when it is an earlier one.</returns>
    public bool End(string run)
    {
        ended.Add(run);

        if (run != ActiveRun)
        {
            return false;
        }

        ActiveRun = null;

        return true;
    }

    /// <summary>
    /// Determines whether a request for approval waits for an answer: the run that works now asks, and the request was not decided already when
    /// the chat came.
    /// </summary>
    /// <param name="requested">The event of the request.</param>
    /// <returns><see langword="true"/> when the user can answer the request.</returns>
    public bool Asks(ServiceEvent requested) => requested.Run == ActiveRun && !description.WasDecided(requested);

    /// <summary>
    /// Takes note that the user stops the run that works now.
    /// </summary>
    public void Stop() => stopped = ActiveRun;

    /// <summary>
    /// Takes note that a run could not be stopped.
    /// </summary>
    /// <param name="run">The run.</param>
    /// <returns><see langword="true"/> when the run still works, and <see langword="false"/> when it ended meanwhile, or the chat left the session.</returns>
    public bool Resume(string run)
    {
        if (run != ActiveRun)
        {
            return false;
        }

        stopped = null;

        return true;
    }

    /// <summary>
    /// Takes note that the chat leaves the session, whose runs go on without it.
    /// </summary>
    public void Leave()
    {
        IsLeft = true;
        ActiveRun = null;
        sending = false;
    }

    private bool canWork(string run) => !IsLeft && !ended.Contains(run);
}
