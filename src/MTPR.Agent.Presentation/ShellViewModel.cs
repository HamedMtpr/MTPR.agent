using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MTPR.Agent.Client;
using MTPR.Agent.Presentation.Services;

namespace MTPR.Agent.Presentation;

/// <summary>
/// The shell of the application: it connects to the agent service, opens the folder of a repository as a workspace of the service,
/// and holds the view of the run in that workspace and the settings. The application contains no agent; what it shows is what the service
/// reports, and what it does are requests to the service. The service that the application started can serve other clients as well, so
/// the shell asks the service what works there before it stops it.
/// </summary>
public sealed class ShellViewModel : ObservableObject
{
    private readonly IServiceConnector connector;
    private readonly IFolderPicker folders;
    private ServiceConnection? connection;
    private ConnectionState state = ConnectionState.Connecting;
    private string status = "Not connected to the agent service yet.";
    private RunViewModel? run;
    private SettingsViewModel? settings;
    private bool isSettingsOpen;
    private string workspacePath = string.Empty;
    private string? problem;

    // The session that the application opened itself, which it closes when the user opens another workspace.
    private string? ownSession;

    // The workspace of the connection before, which is opened again after the application connected again.
    private string? lastWorkspace;

    /// <summary>
    /// Initializes the shell.
    /// </summary>
    /// <param name="connector">Finds the agent service.</param>
    /// <param name="folders">Lets the user choose a folder.</param>
    public ShellViewModel(IServiceConnector connector, IFolderPicker folders)
    {
        ArgumentNullException.ThrowIfNull(connector);
        ArgumentNullException.ThrowIfNull(folders);

        this.connector = connector;
        this.folders = folders;
        ConnectCommand = new AsyncRelayCommand(ConnectAsync, () => state == ConnectionState.Failed);
        BrowseCommand = new AsyncRelayCommand(browseAsync, canOpen);
        OpenCommand = new AsyncRelayCommand(openAsync, () => canOpen() && !string.IsNullOrWhiteSpace(workspacePath));
        ToggleSettingsCommand = new AsyncRelayCommand(toggleSettingsAsync, () => state == ConnectionState.Connected);
    }

    /// <summary>
    /// Gets the title of the application.
    /// </summary>
    public string Title { get; } = "MTPR Agent";

    /// <summary>
    /// Gets the command that connects to the agent service again, after the connection failed or was lost.
    /// </summary>
    public IAsyncRelayCommand ConnectCommand { get; }

    /// <summary>
    /// Gets the command that lets the user choose the folder of a repository, and opens it.
    /// </summary>
    public IAsyncRelayCommand BrowseCommand { get; }

    /// <summary>
    /// Gets the command that opens the folder whose path the user wrote.
    /// </summary>
    public IAsyncRelayCommand OpenCommand { get; }

    /// <summary>
    /// Gets the command that shows the settings, or hides them.
    /// </summary>
    public IAsyncRelayCommand ToggleSettingsCommand { get; }

    /// <summary>
    /// Gets the state of the connection to the agent service.
    /// </summary>
    public ConnectionState State
    {
        get => state;
        private set
        {
            SetProperty(ref state, value);
            OnPropertyChanged(nameof(IsConnected));
            OnPropertyChanged(nameof(IsConnecting));
            OnPropertyChanged(nameof(HasFailed));
            notifyCommands();
        }
    }

    /// <summary>
    /// Gets a value indicating whether the application works with a service.
    /// </summary>
    public bool IsConnected => state == ConnectionState.Connected;

    /// <summary>
    /// Gets a value indicating whether the application looks for a service, or starts one.
    /// </summary>
    public bool IsConnecting => state == ConnectionState.Connecting;

    /// <summary>
    /// Gets a value indicating whether no service could be found or started, or the service cannot be reached any more.
    /// </summary>
    public bool HasFailed => state == ConnectionState.Failed;

    /// <summary>
    /// Gets what the application knows about its connection to the service, in a sentence.
    /// </summary>
    public string Status
    {
        get => status;
        private set => SetProperty(ref status, value);
    }

    /// <summary>
    /// Gets the view of the run in the open workspace; <see langword="null"/> before the application connected.
    /// </summary>
    public RunViewModel? Run
    {
        get => run;
        private set => SetProperty(ref run, value);
    }

    /// <summary>
    /// Gets the settings; <see langword="null"/> before the application connected.
    /// </summary>
    public SettingsViewModel? Settings
    {
        get => settings;
        private set => SetProperty(ref settings, value);
    }

    /// <summary>
    /// Gets a value indicating whether the settings are shown.
    /// </summary>
    public bool IsSettingsOpen
    {
        get => isSettingsOpen;
        private set => SetProperty(ref isSettingsOpen, value);
    }

    /// <summary>
    /// Gets or sets the path of the folder to open, as the user writes it or chooses it.
    /// </summary>
    public string WorkspacePath
    {
        get => workspacePath;
        set
        {
            SetProperty(ref workspacePath, value);
            OpenCommand.NotifyCanExecuteChanged();
        }
    }

    /// <summary>
    /// Gets why the folder could not be opened; <see langword="null"/> when it could.
    /// </summary>
    public string? Problem
    {
        get => problem;
        private set => SetProperty(ref problem, value);
    }

    /// <summary>
    /// Gets how long the shell waits for an answer of the service before it takes the service for one that does not answer.
    /// </summary>
    internal TimeSpan Patience { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Connects to the agent service: to one that runs already, or to one that the application starts. When the application connects again
    /// and its service still answers, it stays with that service, so that nothing that works there is lost.
    /// </summary>
    /// <returns>A task that completes when the application is connected, or when it could not connect.</returns>
    public async Task ConnectAsync()
    {
        State = ConnectionState.Connecting;
        Status = "Connecting to the agent service...";

        if (connection is not { Ended.IsCompleted: false } before || await askAsync(before.Client.GetServiceAsync) is null)
        {
            await leaveAsync();

            try
            {
                enter(await connector.ConnectAsync(CancellationToken.None));
            }
            catch (AgentServiceException exception)
            {
                Status = exception.Message;
                State = ConnectionState.Failed;

                return;
            }
        }

        // The user can close the application while it looks for a service. What it found then is left again.
        if (state == ConnectionState.Closing)
        {
            await leaveAsync();

            return;
        }

        Status = connection!.Started
            ? "Connected to the agent service that the application started."
            : "Connected to an agent service that was running already.";
        State = ConnectionState.Connected;

        // A service that does not answer now is reported as lost by the settings, which the state then shows.
        await settings!.LoadAsync();

        // Without usable settings no run can start, so the settings are the first thing that the user sees.
        IsSettingsOpen = settings.SettingsProblem is not null;

        // A run that the application still follows needs no folder that is opened again.
        if (lastWorkspace is { } folder && canOpen())
        {
            WorkspacePath = folder;
            await openAsync();
        }
    }

    /// <summary>
    /// Leaves the service when the application closes: a service that the application started is stopped, and one that ran already goes on.
    /// A service that stops ends the runs of all its sessions, also those of other clients, so the user is asked before a run is lost.
    /// </summary>
    /// <param name="confirm">Asks the user a question, and gives whether the user said yes.</param>
    /// <returns>Whether the application left the service and can close; <see langword="false"/> when the user said no.</returns>
    public async Task<bool> CloseAsync(Func<string, Task<bool>> confirm)
    {
        ArgumentNullException.ThrowIfNull(confirm);

        HashSet<string> accepted = [];

        // Another client can start a run while the user reads the question, so the service is asked again after the answer,
        // and the user is asked again about what the question before did not name.
        for (var lost = await lostAsync(); !accepted.IsSupersetOf(lost); lost = await lostAsync())
        {
            if (!await confirm(questionAbout(lost)))
            {
                return false;
            }

            accepted.UnionWith(lost);
        }

        Status = "Leaving the agent service...";
        State = ConnectionState.Closing;
        await leaveAsync();

        return true;
    }

    private static string questionAbout(IEnumerable<string> lost) =>
        "Closing the application stops its agent service, and what still works there ends as cancelled:\n\n"
        + string.Join('\n', lost.Select(line => "- " + line))
        + "\n\nClose the application?";

    private static string lineOf(string client, string workspace) => $"the run of {client} in {workspace}";

    /// <returns>What ends as cancelled when the application leaves the service now, in words for the user.</returns>
    private async Task<IReadOnlyList<string>> lostAsync()
    {
        // A service that ran before the application goes on without it, and in a service that ended nothing works any more.
        if (connection is not { Started: true, Ended.IsCompleted: false } current)
        {
            return [];
        }

        if (await askAsync(current.Client.GetSessionsAsync) is not { } sessions)
        {
            return ["any run that works there now; the service does not answer, so the application cannot name it"];
        }

        var working = sessions.SelectMany(
            session => session.Runs.Where(candidate => candidate.Id == session.ActiveRun),
            (session, active) => lineOf(active.Client, session.Workspace));

        // The service may not know a run yet whose start is still on its way.
        return run!.IsStarting
            ? [.. working.Append(lineOf(current.Client.Name, run.Workspace!)).Distinct()]
            : [.. working];
    }

    /// <returns>The answer of the service, or <see langword="null"/> when it gives none in time.</returns>
    private async Task<T?> askAsync<T>(Func<CancellationToken, Task<T>> request)
        where T : class
    {
        using CancellationTokenSource waiting = new(Patience);

        try
        {
            return await request(waiting.Token);
        }
        catch (Exception exception) when (exception is AgentServiceException or OperationCanceledException)
        {
            return null;
        }
    }

    private bool canOpen() => state == ConnectionState.Connected && !run!.IsRunning;

    private async Task browseAsync()
    {
        if (await folders.PickAsync("Open the folder of a repository") is not { } chosen)
        {
            return;
        }

        WorkspacePath = chosen;

        // The service can end, and another client can start a run, while the user looks for the folder.
        if (canOpen())
        {
            await openAsync();
        }
    }

    private async Task openAsync()
    {
        var path = Path.TrimEndingDirectorySeparator(workspacePath.Trim());
        var current = connection!;
        var client = current.Client;
        var view = run!;

        Problem = null;

        // The service and the application can have different current directories, so the service takes a full path only.
        if (!Path.IsPathFullyQualified(path))
        {
            Problem = $"'{path}' is no full path of a folder.";

            return;
        }

        try
        {
            // A workspace has one session in a service, so a session that is open on it already is the one to follow.
            var open = (await client.GetSessionsAsync(CancellationToken.None))
                .FirstOrDefault(session => string.Equals(session.Workspace, path, StringComparison.OrdinalIgnoreCase));
            var session = open ?? await client.OpenSessionAsync(new(path), CancellationToken.None);

            if (ownSession is { } previous && previous != session.Id)
            {
                await view.DetachAsync();
                await closeAsync(client, previous);
            }

            ownSession = open is null || ownSession == session.Id ? session.Id : null;
            lastWorkspace = session.Workspace;
            WorkspacePath = session.Workspace;
            await view.AttachAsync(session);
        }
        catch (AgentServiceException exception)
        {
            Problem = exception.Message;

            // An answer has a status. Without one the request did not arrive, or its answer did not come back.
            if (exception.Status is null)
            {
                lose(current, exception.Message);
            }
        }
    }

    private static async Task closeAsync(AgentServiceClient client, string session)
    {
        try
        {
            await client.CloseSessionAsync(session, CancellationToken.None);
        }
        catch (AgentServiceException)
        {
            // A session that is gone already needs no closing, and one that cannot be closed now ends with its service.
        }
    }

    private async Task toggleSettingsAsync()
    {
        IsSettingsOpen = !isSettingsOpen;

        // Another client can have changed the settings since the application read them.
        if (isSettingsOpen)
        {
            await settings!.LoadAsync();
        }
    }

    private void enter(ServiceConnection found)
    {
        RunViewModel followed = new(found.Client, message => lose(found, message));

        followed.PropertyChanged += (_, _) => notifyCommands();
        Run = followed;
        Settings = new(found.Client, message => lose(found, message));
        connection = found;
        _ = watchAsync(found);
    }

    private async Task watchAsync(ServiceConnection watched)
    {
        await watched.Ended;
        lose(watched, "The agent service ended.");
    }

    private void lose(ServiceConnection lost, string message)
    {
        // A service that the application left is no loss: the application stopped it itself, or does not need it any more.
        if (!ReferenceEquals(connection, lost))
        {
            return;
        }

        Status = $"The connection to the agent service is lost. {message}";
        State = ConnectionState.Failed;
    }

    private async Task leaveAsync()
    {
        var left = connection;

        connection = null;
        ownSession = null;

        if (run is { } view)
        {
            await view.DisposeAsync();
        }

        if (left is not null)
        {
            await left.DisposeAsync();
        }
    }

    private void notifyCommands()
    {
        ConnectCommand.NotifyCanExecuteChanged();
        BrowseCommand.NotifyCanExecuteChanged();
        OpenCommand.NotifyCanExecuteChanged();
        ToggleSettingsCommand.NotifyCanExecuteChanged();
    }
}
