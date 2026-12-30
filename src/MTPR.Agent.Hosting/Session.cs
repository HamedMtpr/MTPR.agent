using System.Globalization;
using System.Text.Json.Nodes;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Configuration;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Paths;

namespace MTPR.Agent.Hosting;

/// <summary>
/// A workspace that a host opened for a user: it runs tasks one after the other, numbers what happens in its runs as events,
/// and keeps those events while it is open. A client that lost its connection reads the events that it missed.
/// The messages among its tasks belong together: each one goes on with the conversation that the messages before it left.
/// A session has the settings of its host, and a permission mode and limits of its own when a user chose them for it.
/// </summary>
public sealed class Session
{
    private readonly Lock gate = new();
    private readonly List<SessionRun> runs = [];
    private readonly string directory;
    private readonly SessionOptions options;
    private readonly SessionHostOptions hostOptions;
    private readonly SessionEventLog log;
    private JsonObject own = [];
    private ConversationMessage? lastMessage;
    private SessionRun? active;
    private bool closed;

    internal Session(string id, string workspace, string directory, SessionOptions options, SessionHostOptions hostOptions)
    {
        Id = id;
        Workspace = workspace;
        this.directory = directory;
        this.options = options;
        this.hostOptions = hostOptions;
        log = new(hostOptions.TimeProvider);
    }

    /// <summary>
    /// Gets the identifier of the session, unique in its host.
    /// </summary>
    public string Id { get; }

    /// <summary>
    /// Gets the full path of the workspace, as it was written when the session was opened.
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
    /// Gets a copy of the settings that the session has of its own, in the form of a configuration file; empty when it has none.
    /// </summary>
    public JsonObject OwnSettings
    {
        get
        {
            lock (gate)
            {
                return own.DeepClone().AsObject();
            }
        }
    }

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
    /// Replaces the settings that the session has of its own: a permission mode and limits, which replace those of its host.
    /// They take effect with the next run.
    /// </summary>
    /// <param name="settings">The settings, in the form of a configuration file; an empty object lets the session work with the settings of its host again.</param>
    /// <exception cref="HostingException">The session is closed, the settings cannot be used, or they contain something that a session cannot have of its own.</exception>
    public void ChangeSettings(JsonObject settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        change(_ => settings.DeepClone().AsObject());
    }

    /// <summary>
    /// Changes single settings among those that the session has of its own. What the changes do not name stays as it is, also when somebody
    /// else changed it a moment before. They take effect with the next run.
    /// </summary>
    /// <param name="changes">
    /// The changes, in the form of a configuration file; <c>null</c> in the place of a value removes the setting, so that the one of the host
    /// holds again.
    /// </param>
    /// <exception cref="HostingException">The session is closed, the settings cannot be used with the changes, or they contain something that a session
    /// cannot have of its own.</exception>
    public void UpdateSettings(JsonObject changes)
    {
        ArgumentNullException.ThrowIfNull(changes);

        change(settings => ConfigurationPatch.Apply(settings, changes));
    }

    /// <summary>
    /// Reads the settings that the next run of the session works with: those of its host, with those that the session has of its own.
    /// </summary>
    /// <returns>The settings.</returns>
    /// <exception cref="HostingException">The settings cannot be used.</exception>
    public AgentConfiguration ReadConfiguration() => read(OwnSettings);

    /// <summary>
    /// Starts a run. The run works apart from the caller; its events tell what it does, and <see cref="SessionRun.Completion"/> how it ended.
    /// </summary>
    /// <param name="task">What the run works on.</param>
    /// <param name="model">The model that answers the agent; <see langword="null"/> for a workflow, which calls no model.</param>
    /// <param name="client">The client that starts the run; the audit log records it.</param>
    /// <param name="service">
    /// Which service answers a message, in words that the host chooses, such as the name and the address of a provider. When it changes, the conversation
    /// goes on with a digest of the messages before, because the messages of one service are not sent to another one as they are.
    /// </param>
    /// <returns>The run.</returns>
    /// <exception cref="HostingException">The session is closed or runs a task already, it keeps no checkpoints for an engineering task,
    /// or the settings of the run cannot be used, such as a directory in which no audit log can be written.</exception>
    public SessionRun Start(SessionTask task, ILanguageModel? model, string client, string service = "")
    {
        ArgumentNullException.ThrowIfNull(task);
        ArgumentException.ThrowIfNullOrWhiteSpace(client);
        ArgumentNullException.ThrowIfNull(service);

        if (task.Kind != SessionTaskKind.Workflow)
        {
            ArgumentNullException.ThrowIfNull(model);
        }

        // Only the engineering tasks keep checkpoints: a coding task, a message and a workflow run without a place for them.
        if (task.Kind is SessionTaskKind.Engineering or SessionTaskKind.Continuation && options.CheckpointDirectory is null)
        {
            throw new HostingException($"The session '{Id}' keeps no checkpoints, so it cannot run an engineering task.");
        }

        SessionRun run;

        lock (gate)
        {
            ensureOpen();

            if (active is { } busy)
            {
                throw new HostingException(HostingProblem.Conflict, $"The session '{Id}' runs '{busy.Id}'. A session runs one task at a time.");
            }

            var message = task.Kind == SessionTaskKind.Message ? nextMessage(task, service) : null;
            RunStart start = new(string.Create(CultureInfo.InvariantCulture, $"run-{runs.Count + 1}"), task, model, client, read(own))
            {
                OwnSettings = own,
                Message = message,
            };

            run = SessionRun.Create(this, start, options, hostOptions, log);
            runs.Add(run);
            active = run;

            // A message whose run could not be created is not a part of the conversation, and the next one takes its number.
            lastMessage = message ?? lastMessage;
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
    /// Determines whether a directory is the workspace of the session.
    /// </summary>
    /// <remarks>
    /// The workspace is where its path leads now: since the session was opened, a link can have got another target, and a directory a name in
    /// another case. The path is followed only when it can lead to the directory at all, so that nobody waits for the drive of another workspace.
    /// </remarks>
    /// <param name="path">The full path by which somebody asks for the directory.</param>
    /// <param name="identity">The identity of the directory.</param>
    internal bool WorksIn(string path, string identity) =>
        (alike(Workspace, path) || alike(directory, identity)) && DirectoryIdentity.Of(Workspace) == identity;

    /// <summary>
    /// Takes note that the active run ended, so that the next one can start, and publishes its end.
    /// </summary>
    /// <param name="publish">Gives the run its result, and adds its end to the events.</param>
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

    /// <summary>
    /// Closes the session when nobody used it: no run was started in it, and it has no settings of its own. Otherwise its conversation, or
    /// what somebody chose for it, would be lost, and the session stays open.
    /// </summary>
    /// <returns>Whether the session is closed now.</returns>
    internal bool CloseIfUnused()
    {
        // Runs start and settings change under the same gate. Whatever came first is seen here, and whatever comes later is refused.
        lock (gate)
        {
            if (closed)
            {
                return true;
            }

            if (runs.Count > 0 || own.Count > 0)
            {
                return false;
            }

            closed = true;
        }

        log.Complete();

        return true;
    }

    private static bool alike(string first, string second) => first.Equals(second, StringComparison.OrdinalIgnoreCase);

    private static IEnumerable<string> sharedSettings(KeyValuePair<string, JsonNode?> section) =>
        section.Key switch
        {
            "limits" => [],
            "permissions" => section.Value!.AsObject().Select(setting => setting.Key).Where(name => name != "mode").Select(name => $"permissions.{name}"),
            _ => [section.Key],
        };

    private static JsonNode? costLimitOf(JsonObject settings) => settings["limits"]?["maxCost"];

    /// <summary>
    /// Changes the settings that the session has of its own, and keeps the ones before when the new ones are refused.
    /// </summary>
    /// <param name="next">Makes the new settings from the ones before. A run that works reads those as well, so they are not touched.</param>
    private void change(Func<JsonObject, JsonObject> next)
    {
        // Nobody else changes the settings between the reading of the ones before and the keeping of the new ones.
        lock (gate)
        {
            ensureOpen();

            var changed = next(own);
            var configuration = read(changed);

            // The settings have the form of a configuration by now, so what is refused here is only what a session shares with its host.
            if (changed.SelectMany(sharedSettings).FirstOrDefault() is { } shared)
            {
                throw new HostingException($"A session has a permission mode and limits of its own, but not '{shared}'.");
            }

            // A run would refuse to start for the same reason, so whoever limits the cost learns it at once. A limit that was there before
            // keeps nobody from changing another setting: the price of the model can be gone since somebody set it.
            if (costLimitOf(changed) is { } limit && !JsonNode.DeepEquals(limit, costLimitOf(own)) && configuration.CostLimitProblem is { } problem)
            {
                throw new HostingException(problem);
            }

            own = changed;
        }
    }

    // Whoever calls this holds the gate, so the session does not close before the caller is done.
    private void ensureOpen()
    {
        if (closed)
        {
            throw new HostingException(HostingProblem.Conflict, $"The session '{Id}' is closed.");
        }
    }

    private ConversationMessage nextMessage(SessionTask task, string service)
    {
        var message = lastMessage is null || task.StartsConversation
            ? ConversationMessage.First((lastMessage?.Position.Conversation ?? 0) + 1)
            : lastMessage.Next();

        message.Conversation.Service = service;

        return message;
    }

    private AgentConfiguration read(JsonObject settings)
    {
        try
        {
            return options.Settings.Read(settings.Count == 0 ? null : settings);
        }
        catch (ConfigurationException exception)
        {
            throw new HostingException(exception.Message, exception);
        }
    }
}
