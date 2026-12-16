using System.Globalization;

namespace MTPR.Agent.Hosting;

/// <summary>
/// Opens sessions on workspaces and keeps them until they are closed. It has no user interface and no network:
/// the agent service is a transport on top of it, and the evaluation runner and the tests use it directly.
/// </summary>
public sealed class SessionHost : IAsyncDisposable
{
    private readonly Lock gate = new();
    private readonly List<Session> sessions = [];
    private readonly SessionHostOptions options;
    private int opened;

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
    /// <exception cref="HostingException">The workspace does not exist, or a session of the host is open on it.</exception>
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
            // Two sessions in one workspace would change the same files. The comparison ignores case, as the file systems of Windows and macOS do.
            if (sessions.Find(session => string.Equals(session.Workspace, workspace, StringComparison.OrdinalIgnoreCase)) is { } open)
            {
                throw new HostingException(HostingProblem.Conflict, $"The workspace '{workspace}' is open in the session '{open.Id}'.");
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
    /// Closes a session. Its run, when one works, is stopped and waited for.
    /// </summary>
    /// <param name="id">The identifier of the session.</param>
    /// <returns>Whether an open session had the identifier.</returns>
    public async Task<bool> CloseAsync(string id)
    {
        Session? closing;

        lock (gate)
        {
            closing = sessions.Find(session => session.Id == id);

            if (closing is null)
            {
                return false;
            }

            sessions.Remove(closing);
        }

        await closing.CloseAsync();

        return true;
    }

    /// <summary>
    /// Closes every session.
    /// </summary>
    /// <returns>A task that completes when every run stopped.</returns>
    public async ValueTask DisposeAsync()
    {
        List<Session> closing;

        lock (gate)
        {
            closing = [.. sessions];
            sessions.Clear();
        }

        foreach (var session in closing)
        {
            await session.CloseAsync();
        }
    }
}
