using System.Globalization;
using MTPR.Agent.Core.Paths;

namespace MTPR.Agent.Hosting;

/// <summary>
/// Opens sessions on workspaces and keeps them until they are closed. It has no user interface and no network:
/// the agent service is a transport on top of it, and the evaluation runner and the tests use it directly.
/// A workspace has one session at a time, whatever path leads to it: a session that is being closed keeps its workspace until its run has ended.
/// The host alone decides which paths lead to one workspace, so whoever wants the session of a workspace asks the host for it.
/// </summary>
public sealed class SessionHost : IAsyncDisposable
{
    // Sessions open one after the other, so that of two requests for one workspace the second one finds the session of the first.
    private readonly Lock opening = new();
    private readonly Lock gate = new();
    private readonly List<Session> sessions = [];

    // A run that is stopped ends at its next step, which can take as long as a build. Until then a second session would change
    // the same files, so a session that is being closed keeps its workspace.
    private readonly List<Session> closing = [];
    private readonly SessionHostOptions options;
    private int opened;
    private bool disposed;

    /// <summary>
    /// Initializes a host.
    /// </summary>
    /// <param name="options">What the sessions share; the defaults when omitted.</param>
    /// <exception cref="ArgumentOutOfRangeException">The time that a request for approval waits is not positive.</exception>
    public SessionHost(SessionHostOptions? options = null)
    {
        this.options = options ?? new();

        if (this.options.ApprovalTimeout <= TimeSpan.Zero && this.options.ApprovalTimeout != Timeout.InfiniteTimeSpan)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                this.options.ApprovalTimeout,
                "A request for approval waits for a positive time, or until its run stops.");
        }
    }

    /// <summary>
    /// Gets the open sessions, the first one first.
    /// </summary>
    public IReadOnlyList<Session> Sessions
    {
        get
        {
            lock (gate)
            {
                return [.. sessions];
            }
        }
    }

    /// <summary>
    /// Opens a session on a workspace.
    /// </summary>
    /// <param name="sessionOptions">The workspace, the settings of the runs, the knowledge and the checkpoints.</param>
    /// <returns>The session.</returns>
    /// <exception cref="HostingException">The workspace does not exist or cannot be opened, a session of the host is open on it or is being closed,
    /// or the host is disposed.</exception>
    public Session Open(SessionOptions sessionOptions) => open(sessionOptions, join: false).Session;

    /// <summary>
    /// Gets the open session of a workspace, or opens one when the workspace has none. Both happen as one step: whoever asks at the same time
    /// gets the same session.
    /// </summary>
    /// <param name="sessionOptions">
    /// The workspace, the settings of the runs, the knowledge and the checkpoints. A session that is open keeps what it was opened with.
    /// </param>
    /// <returns>The session, and whether it was opened now.</returns>
    /// <exception cref="HostingException">The workspace does not exist or cannot be opened, its session is being closed, or the host is disposed.</exception>
    public (Session Session, bool Opened) OpenOrJoin(SessionOptions sessionOptions) => open(sessionOptions, join: true);

    /// <summary>
    /// Finds an open session.
    /// </summary>
    /// <param name="id">The identifier of the session.</param>
    /// <returns>The session, or <see langword="null"/> when no open session has the identifier.</returns>
    public Session? Find(string id)
    {
        lock (gate)
        {
            return sessions.Find(session => session.Id == id);
        }
    }

    /// <summary>
    /// Finds the open session of a workspace.
    /// </summary>
    /// <param name="workspace">A path of the workspace.</param>
    /// <returns>The session, or <see langword="null"/> when no session is open on the workspace.</returns>
    public Session? FindByWorkspace(string workspace)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workspace);

        var path = fullPathOf(workspace);
        var identity = DirectoryIdentity.Of(path);

        return Sessions.FirstOrDefault(session => session.WorksIn(path, identity));
    }

    /// <summary>
    /// Closes a session. Its run, when one works, is stopped and waited for, and until then no session opens on its workspace.
    /// </summary>
    /// <param name="id">The identifier of the session.</param>
    /// <returns>Whether an open session had the identifier.</returns>
    public async Task<bool> CloseAsync(string id)
    {
        Session? session;

        lock (gate)
        {
            session = sessions.Find(candidate => candidate.Id == id);

            if (session is null)
            {
                return false;
            }

            sessions.Remove(session);
            closing.Add(session);
        }

        await closeAsync(session);

        return true;
    }

    /// <summary>
    /// Gives a session up for somebody who opened it and does not need it any more. It is closed when nobody used it: no run was started in it,
    /// and it has no settings of its own. A session that somebody used stays open, and a run that works in it goes on. Both are decided as one
    /// step with what others do in the session at the same time: a run either starts in a session that stays open, or it is refused.
    /// </summary>
    /// <param name="id">The identifier of the session.</param>
    /// <returns>Whether the session is closed now, or <see langword="null"/> when no open session has the identifier.</returns>
    public bool? Release(string id)
    {
        if (Find(id) is not { } session)
        {
            return null;
        }

        // The session decides while the gate of the host is open: it waits for a run that starts there at this moment and reads its settings
        // from a drive, and nobody else has to wait for that.
        if (!session.CloseIfUnused())
        {
            return false;
        }

        lock (gate)
        {
            sessions.Remove(session);
        }

        return true;
    }

    /// <summary>
    /// Closes every session, also those that are being closed already, and opens none any more.
    /// </summary>
    /// <returns>A task that completes when every run stopped.</returns>
    public async ValueTask DisposeAsync()
    {
        List<Session> all;

        lock (gate)
        {
            disposed = true;
            closing.AddRange(sessions);
            sessions.Clear();
            all = [.. closing];
        }

        // Closing a session that is being closed already waits for the end of its run.
        foreach (var session in all)
        {
            await closeAsync(session);
        }
    }

    private static string fullPathOf(string workspace) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(workspace));

    // A link is there also when its target is gone, so the user learns where it leads.
    private static string identityOf(string workspace)
    {
        try
        {
            return DirectoryIdentity.Find(workspace) ?? throw new HostingException(
                new DirectoryInfo(workspace).LinkTarget is { } target
                    ? $"The workspace '{workspace}' is a link to '{target}', where no directory exists."
                    : $"The workspace '{workspace}' does not exist.");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new HostingException($"The workspace '{workspace}' cannot be opened. {exception.Message}", exception);
        }
    }

    private (Session Session, bool Opened) open(SessionOptions sessionOptions, bool join)
    {
        ArgumentNullException.ThrowIfNull(sessionOptions);
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionOptions.Workspace);
        ArgumentNullException.ThrowIfNull(sessionOptions.Settings);

        var workspace = fullPathOf(sessionOptions.Workspace);
        var identity = identityOf(workspace);

        lock (opening)
        {
            List<Session> known;

            lock (gate)
            {
                known = [.. sessions, .. closing];
            }

            // The file system is asked while the gate is open, so that nobody who only reads the sessions waits for a drive. No session opens
            // meanwhile, but the one that is found can be closed, so it is looked up again afterwards.
            var holder = known.Find(session => session.WorksIn(workspace, identity));

            lock (gate)
            {
                if (disposed)
                {
                    throw new HostingException(HostingProblem.Conflict, "The session host is closed, so it opens no session any more.");
                }

                // Two sessions in one workspace would change the same files.
                if (sessions.Find(session => session == holder) is { } working)
                {
                    return join
                        ? (working, false)
                        : throw new HostingException(HostingProblem.Conflict, $"The workspace '{workspace}' is open in the session '{working.Id}'.");
                }

                if (closing.Find(session => session == holder) is { } leaving)
                {
                    throw new HostingException(
                        HostingProblem.Conflict,
                        $"The workspace '{workspace}' is still used by the session '{leaving.Id}', which is being closed. Its run ends at its next step.");
                }

                opened++;

                Session created = new(string.Create(CultureInfo.InvariantCulture, $"session-{opened}"), workspace, identity, sessionOptions, options);

                sessions.Add(created);

                return (created, true);
            }
        }
    }

    private async Task closeAsync(Session session)
    {
        await session.CloseAsync();

        lock (gate)
        {
            closing.Remove(session);
        }
    }
}
