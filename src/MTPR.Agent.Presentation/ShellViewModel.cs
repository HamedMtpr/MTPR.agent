using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MTPR.Agent.Client;
using MTPR.Agent.Presentation.Services;

namespace MTPR.Agent.Presentation;

/// <summary>
/// The shell of the application: it connects to the agent service, opens the folder of a repository as a workspace of the service,
/// and holds the view of the run in that workspace and the settings. The application contains no agent; what it shows is what the service
/// reports, and what it does are requests to the service.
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
    /// Gets what the user is asked before the application closes; <see langword="null"/> when nothing is lost by closing it.
    /// A run in a service that ran before the application goes on without it, so nothing is asked then.
    /// </summary>
    public string? CloseQuestion =>
        connection is { Started: true } && run!.IsRunning
            ? "A run is still working. When the application closes, it stops its agent service, and the run ends as cancelled. Close the application?"
            : null;

    /// <summary>
    /// Connects to the agent service: to one that runs already, or to one that the application starts.
    /// </summary>
    /// <returns>A task that completes when the application is connected, or when it could not connect.</returns>
    public async Task ConnectAsync()
    {
        await leaveAsync();
        State = ConnectionState.Connecting;
        Status = "Connecting to the agent service...";

        ServiceConnection found;

        try
        {
            found = await connector.ConnectAsync(CancellationToken.None);
        }
        catch (AgentServiceException exception)
        {
            Status = exception.Message;
            State = ConnectionState.Failed;

            return;
        }

        SettingsViewModel loaded = new(found.Client, lose);
        RunViewModel followed = new(found.Client, lose);

        followed.PropertyChanged += (_, _) => notifyCommands();
        Settings = loaded;
        Run = followed;
        connection = found;
        Status = found.Started
            ? "Connected to the agent service that the application started."
            : "Connected to an agent service that was running already.";
        State = ConnectionState.Connected;
        _ = watchAsync(found);

        // A service that does not answer now is reported as lost by the settings, which the state then shows.
        await loaded.LoadAsync();

        // Without usable settings no run can start, so the settings are the first thing that the user sees.
        IsSettingsOpen = loaded.SettingsProblem is not null;

        if (lastWorkspace is { } before)
        {
            WorkspacePath = before;
            await openAsync();
        }
    }

    /// <summary>
    /// Leaves the service when the application closes: a service that the application started is stopped, and one that ran already goes on.
    /// </summary>
    /// <returns>A task that completes when the application left the service.</returns>
    public Task ShutdownAsync() => leaveAsync();

    private bool canOpen() => state == ConnectionState.Connected && !run!.IsRunning;

    private async Task browseAsync()
    {
        if (await folders.PickAsync("Open the folder of a repository") is { } chosen)
        {
            WorkspacePath = chosen;
            await openAsync();
        }
    }

    private async Task openAsync()
    {
        var path = Path.TrimEndingDirectorySeparator(workspacePath.Trim());
        var client = connection!.Client;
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
                lose(exception.Message);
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

    private async Task watchAsync(ServiceConnection watched)
    {
        await watched.Ended;

        // A service that the application stopped itself is no loss.
        if (ReferenceEquals(connection, watched))
        {
            lose("The agent service ended.");
        }
    }

    private void lose(string message)
    {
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
        OnPropertyChanged(nameof(CloseQuestion));
    }
}
