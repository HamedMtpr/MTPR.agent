using System.Globalization;

namespace MTPR.Agent.Hosting;

/// <summary>
/// Opens sessions on workspaces and keeps them until they are closed. It has no user interface and no network:
/// the agent service is a transport on top of it, and the evaluation runner and the tests use it directly.
/// A workspace has one session at a time: a session that is being closed keeps its workspace until its run has ended.
/// </summary>
public sealed class SessionHost : IAsyncDisposable
{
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
    /// <exception cref="HostingException">The workspace does not exist, a session of the host is open on it or is being closed,
    /// or the host is disposed.</exception>
    public Session Open(SessionOptions sessionOptions)
    {
        ArgumentNullException.ThrowIfNull(sessionOptions);
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionOptions.Workspace);
        ArgumentNullException.ThrowIfNull(sessionOptions.Settings);

        var workspace = Path.TrimEndingDirectorySeparator(Path.GetFullPath(sessionOptions.Workspace));

        if (!Directory.Exists(workspace))
        {
            throw new HostingException($"The workspace '{workspace}' does not exist.");
        }

        lock (gate)
        {
            if (disposed)
            {
                throw new HostingException(HostingProblem.Conflict, "The session host is closed, so it opens no session any more.");
            }

            // Two sessions in one workspace would change the same files. The comparison ignores case, as the file systems of Windows and macOS do.
            if (sessions.Find(session => sameWorkspace(session, workspace)) is { } open)
            {
                throw new HostingException(HostingProblem.Conflict, $"The workspace '{workspace}' is open in the session '{open.Id}'.");
            }

            if (closing.Find(session => sameWorkspace(session, workspace)) is { } leaving)
            {
                throw new HostingException(
                    HostingProblem.Conflict,
                    $"The workspace '{workspace}' is still used by the session '{leaving.Id}', which is being closed. Its run ends at its next step.");
            }

            opened++;

            Session created = new(string.Create(CultureInfo.InvariantCulture, $"session-{opened}"), workspace, sessionOptions, options);

            sessions.Add(created);

            return created;
        }
    }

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

    private static bool sameWorkspace(Session session, string workspace) => string.Equals(session.Workspace, workspace, StringComparison.OrdinalIgnoreCase);

    private async Task closeAsync(Session session)
    {
        await session.CloseAsync();

        lock (gate)
        {
            closing.Remove(session);
        }
    }
}
