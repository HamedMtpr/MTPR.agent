using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MTPR.Agent.Client;
using MTPR.Agent.Presentation.Chat;
using MTPR.Agent.Presentation.Services;

namespace MTPR.Agent.Presentation;

/// <summary>
/// The shell of the application: it connects to the agent service, opens the folder of a repository as a workspace of the service,
/// and holds the chat about that workspace and the settings. The application contains no agent; what it shows is what the service
/// reports, and what it does are requests to the service. The service that the application started can serve other clients as well, so
/// the shell asks the user before a run is lost with it: when the application closes, and when it connects again because its service does
/// not answer.
/// </summary>
public sealed class ShellViewModel : ObservableObject
{
    private const string connecting = "Connecting to the agent service...";

    private readonly IServiceConnector connector;
    private readonly IFolderPicker folders;
    private readonly IConfirmation confirmation;
    private ServiceConnection? connection;
    private ConnectionState state = ConnectionState.Connecting;
    private string status = "Not connected to the agent service yet.";
    private ChatViewModel? chat;
    private SettingsViewModel? settings;
    private bool isSettingsOpen;
    private string workspacePath = string.Empty;
    private string? problem;

    // The sessions that the application opened itself. It gives them up when the user opened another folder.
    private readonly HashSet<string> ownSessions = [];

    // The session of the folder that was opened last. The application keeps it, also when the chat lost its events and does not follow it any more.
    private string? lastSession;

    // The workspace of the connection before, which is opened again after the application connected again.
    private string? lastWorkspace;

    // The number of the folder that was chosen last. The service can take long to find a folder, such as one on a drive that is slow to answer,
    // and the user can choose another one meanwhile. An answer for an earlier number comes too late then.
    private int lastChoice;

    // How many folders are on their way. When none is, the application gives up the sessions that it does not need.
    private int openings;
    private Task releasing = Task.CompletedTask;

    // Whether the application decides with the user if it stops its service. It asks one question at a time, and what else would ask
    // meanwhile gives way. When the user agreed to close the application, the decision is final.
    private bool deciding;

    /// <summary>
    /// Initializes the shell.
    /// </summary>
    /// <param name="connector">Finds the agent service.</param>
    /// <param name="folders">Lets the user choose a folder.</param>
    /// <param name="confirmation">Asks the user before the application stops a service in which a run can be lost.</param>
    public ShellViewModel(IServiceConnector connector, IFolderPicker folders, IConfirmation confirmation)
    {
        ArgumentNullException.ThrowIfNull(connector);
        ArgumentNullException.ThrowIfNull(folders);
        ArgumentNullException.ThrowIfNull(confirmation);

        this.connector = connector;
        this.folders = folders;
        this.confirmation = confirmation;
        ConnectCommand = new AsyncRelayCommand(ConnectAsync, () => state == ConnectionState.Failed);
        BrowseCommand = new AsyncRelayCommand(browseAsync, canOpen);
        OpenCommand = new AsyncRelayCommand(openAsync, () => canOpen() && !string.IsNullOrWhiteSpace(workspacePath));
        ToggleSettingsCommand = new AsyncRelayCommand(toggleSettingsAsync, canToggleSettings);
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
    /// Gets the command that shows the settings, or hides them. What the user changed there and did not save goes when they are hidden.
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
    /// Gets the chat about the open workspace; <see langword="null"/> before the application connected.
    /// </summary>
    public ChatViewModel? Chat
    {
        get => chat;
        private set => SetProperty(ref chat, value);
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
    /// and its service still answers, it stays with that service, so that nothing that works there is lost. When a service that the
    /// application started does not answer, the user is asked before it is stopped for another one.
    /// </summary>
    /// <returns>A task that completes when the application is connected, or when it is not: it could not connect, or the user said no.</returns>
    public async Task ConnectAsync()
    {
        show(ConnectionState.Connecting, connecting);

        if (!await answersAsync() && !await connectAnewAsync())
        {
            return;
        }

        // The user can close the application while it looks for a service. What it found then is left again.
        if (state == ConnectionState.Closing)
        {
            await leaveAsync();

            return;
        }

        show(
            ConnectionState.Connected,
            connection!.Started ? "Connected to the agent service that the application started." : "Connected to an agent service that was running already.");

        var choice = lastChoice;

        // Settings that are open can hold something that the user did not save, and it is not lost with the connection. A service that does not
        // answer now is reported as lost by the settings, which the state then shows.
        await settings!.LoadAsync(keepsEdits: isSettingsOpen);

        // Without usable settings no run can start, so the settings are the first thing that the user sees.
        IsSettingsOpen = isSettingsOpen || settings.SettingsProblem is not null;

        // A run that the application still follows needs no folder that is opened again, and neither does a user who chose one meanwhile.
        if (lastWorkspace is { } folder && choice == lastChoice && canOpen())
        {
            WorkspacePath = folder;
            await openAsync();
        }
        else if (state == ConnectionState.Connected && chat!.Settings is { } followed)
        {
            // A folder that is opened reads the settings of its session. This one stays open, and the answer to a change of them can be lost
            // with the connection, so they are read here.
            await followed.LoadAsync();
        }
    }

    /// <summary>
    /// Leaves the service when the application closes: a service that the application started is stopped, and one that ran already goes on.
    /// A service that stops ends the runs of all its sessions, also those of other clients, so the user is asked before a run is lost.
    /// </summary>
    /// <returns>
    /// Whether the application left the service and can close. It is <see langword="false"/> when the user said no, and for a request that
    /// comes while the user is asked already, or while the application leaves the service.
    /// </returns>
    public async Task<bool> CloseAsync()
    {
        if (deciding)
        {
            return false;
        }

        deciding = true;

        HashSet<LostRun> accepted = [];

        // A service that ran before the application goes on without it, and in a service that ended nothing works any more.
        while (connection is { Started: true, Ended.IsCompleted: false } leaving)
        {
            var lost = await lostAsync(leaving);

            // The service can end, and the application can leave it for another one, while it is asked.
            if (!ReferenceEquals(connection, leaving) || leaving.Ended.IsCompleted)
            {
                continue;
            }

            if (accepted.IsSupersetOf(lost))
            {
                break;
            }

            if (!await confirmation.ConfirmAsync(questionAbout("Closing the application", lost, accepted.Count > 0, "Close the application?")))
            {
                deciding = false;

                return false;
            }

            // Runs end and others start while the user reads the question, so the service is asked again after the answer, and the user
            // is asked again about every run that no question named, also when it replaced one that a question named.
            accepted.UnionWith(lost);
        }

        show(ConnectionState.Closing, "Leaving the agent service...");
        await leaveAsync();

        return true;
    }

    private static string questionAbout(string action, IEnumerable<LostRun> lost, bool again, string question)
    {
        var change = again ? ". The list changed since the last question" : string.Empty;

        return $"{action} stops its agent service, and what still works there ends as cancelled{change}:\n\n"
            + string.Join('\n', lost.Select(ending => "- " + ending.Description))
            + $"\n\n{question}";
    }

    private static LostRun unnamed(ServiceConnection service) =>
        new(service, null, null, "any run that works there now; the service does not answer, so the application cannot name it");

    /// <returns>What ends as cancelled when the application stops a service now.</returns>
    private async Task<IReadOnlyList<LostRun>> lostAsync(ServiceConnection service)
    {
        var sessions = await askAsync(async cancellationToken =>
        {
            // The service does not know the run of a message yet that is still on its way, so the answer to it is waited for first.
            await (chat!.SendCommand.ExecutionTask ?? Task.CompletedTask).WaitAsync(cancellationToken);

            return await service.Client.GetSessionsAsync(cancellationToken);
        });

        return sessions is null
            ? [unnamed(service)]
            :
            [
                .. sessions.SelectMany(
                    session => session.Runs.Where(candidate => candidate.Id == session.ActiveRun),
                    (session, active) => new LostRun(service, session.Id, active.Id, $"{active.Id} of {active.Client} in {session.Workspace}")),
            ];
    }

    /// <returns>Whether the application is connected to a service that still answers.</returns>
    private async Task<bool> answersAsync() =>
        connection is { Ended.IsCompleted: false } current && await askAsync(current.Client.GetServiceAsync) is not null;

    /// <summary>
    /// Leaves the service that the application was connected to before, and connects to another one.
    /// </summary>
    /// <returns>Whether the application has a service now.</returns>
    private async Task<bool> connectAnewAsync()
    {
        // Leaving a service stops it when the application started it, and a run can still work there although it does not answer.
        if (connection is { Started: true, Ended.IsCompleted: false } silent)
        {
            lose(silent, "The agent service does not answer.");

            // A user who closes the application at this moment decides about the service with that.
            if (deciding)
            {
                return false;
            }

            deciding = true;

            var agreed = await confirmation.ConfirmAsync(
                questionAbout("Connecting the application again", [unnamed(silent)], again: false, "Stop the service and connect again?"));

            deciding = false;

            if (!agreed)
            {
                return false;
            }

            show(ConnectionState.Connecting, connecting);

            // The service can answer again by now, and then nothing has to be lost.
            if (await answersAsync())
            {
                return true;
            }
        }

        await leaveAsync();

        // An application that was closed meanwhile needs no other service.
        if (state == ConnectionState.Closing)
        {
            return false;
        }

        try
        {
            enter(await connector.ConnectAsync(CancellationToken.None));

            return true;
        }
        catch (AgentServiceException exception)
        {
            show(ConnectionState.Failed, exception.Message);

            return false;
        }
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

    private bool canOpen() => state == ConnectionState.Connected && !chat!.IsRunning;

    // What the service refuses is shown in the settings, so they stay open until its answer is there.
    private bool canToggleSettings() => state == ConnectionState.Connected && !settings!.IsBusy;

    private async Task browseAsync()
    {
        if (await folders.PickAsync("Open the folder of a repository") is not { } chosen)
        {
            return;
        }

        WorkspacePath = chosen;

        // The service can end while the user looks for the folder. When another client started a run meanwhile, the folder is not opened either,
        // and the user is told why, as with one that was on its way already.
        if (state == ConnectionState.Connected)
        {
            await openAsync();
        }
    }

    private async Task openAsync()
    {
        var path = Path.TrimEndingDirectorySeparator(workspacePath.Trim());
        var current = connection!;
        var choice = ++lastChoice;

        Problem = null;

        // The service and the application can have different current directories, so the service takes a full path only.
        if (!Path.IsPathFullyQualified(path))
        {
            Problem = $"'{path}' is no full path of a folder.";

            return;
        }

        WorkspacePath = path;
        openings++;
        await joinAsync(current, path, choice);
        openings--;

        // The answer for a folder that is still on its way can be a session that would be given up here, so that waits until there is none.
        if (openings == 0 && connection is { } service)
        {
            releasing = releaseUnneededAsync(service.Client);
            await releasing;
        }
    }

    /// <summary>
    /// Lets the service find a folder, and shows it unless the user did something else meanwhile.
    /// </summary>
    private async Task joinAsync(ServiceConnection current, string path, int choice)
    {
        // The service would still find a session that the application gives up at this moment, and close it right afterwards.
        await releasing;

        try
        {
            // A workspace has one session in a service, so a session that is open on it already is the one to follow. Two paths that look
            // alike can lead to two folders, and two different ones to a single folder, so the service finds the session and not the application.
            var (session, opened) = await current.Client.JoinSessionAsync(new(path), CancellationToken.None);

            // The numbers of the sessions start again in every service, so this one means nothing any more when the application left the service.
            if (opened && ReferenceEquals(connection, current))
            {
                ownSessions.Add(session.Id);
            }

            // The user chose another folder since, or connected the application again.
            if (choice != lastChoice)
            {
                return;
            }

            // A run that started meanwhile keeps the user where it works, because another folder would show neither what it does nor what it
            // asks. When it works in this folder, the folder is open already.
            if (chat!.IsRunning)
            {
                if (session.Id != lastSession)
                {
                    Problem = $"A run works in '{chat.Workspace}' now, so '{path}' was not opened. Open it when the run has ended.";
                }

                return;
            }

            lastSession = session.Id;
            lastWorkspace = session.Workspace;

            // What the user writes while the folder is on its way is the path of the next one.
            if (workspacePath == path)
            {
                WorkspacePath = session.Workspace;
            }

            // The settings of the session are read after every change that the user made before, so what was chosen for the previous session is
            // with the service by the time that the application gives that session up.
            await chat.AttachAsync(session);
        }
        catch (AgentServiceException exception)
        {
            if (choice == lastChoice)
            {
                Problem = exception.Message;
            }

            // An answer has a status. Without one the request did not arrive, or its answer did not come back.
            if (exception.Status is null)
            {
                lose(current, exception.Message);
            }
        }
    }

    /// <summary>
    /// Gives up the sessions that the application opened itself and does not need any more.
    /// </summary>
    private async Task releaseUnneededAsync(AgentServiceClient client)
    {
        string[] unneeded = [.. ownSessions.Where(session => session != lastSession)];

        ownSessions.ExceptWith(unneeded);

        foreach (var session in unneeded)
        {
            await releaseAsync(client, session);
        }
    }

    private static async Task releaseAsync(AgentServiceClient client, string session)
    {
        try
        {
            // The user finds the conversation of a session again when the folder is opened another time, so only a session that nobody used is
            // closed. Another client can start a run in it at this very moment, so the service decides about that, in one step with the closing.
            await client.ReleaseSessionAsync(session, CancellationToken.None);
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
        // A run works with the settings that the service has when it starts, so the messages wait for the changes of the settings before them.
        RequestSequence requests = new();

        // What the user was writing when the connection was lost is not lost with it.
        ChatViewModel followed = new(found.Client, requests, message => lose(found, message)) { MessageText = chat?.MessageText ?? string.Empty };

        followed.PropertyChanged += (_, _) => notifyCommands();
        Chat = followed;

        // The price of the model decides whether the cost of a run can be limited, so the settings of the session are read again as well.
        SettingsViewModel shown = new(
            found.Client,
            requests,
            message => lose(found, message),
            () => followed.Settings?.LoadAsync() ?? Task.CompletedTask,
            isSettingsOpen ? settings : null);

        shown.PropertyChanged += (_, _) => notifyCommands();
        Settings = shown;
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

        show(ConnectionState.Failed, $"The connection to the agent service is lost. {message}");
    }

    private void show(ConnectionState next, string words)
    {
        // An application that closes does nothing else any more, whatever the service or the search for one still brings.
        if (state == ConnectionState.Closing)
        {
            return;
        }

        Status = words;
        State = next;
    }

    private async Task leaveAsync()
    {
        var left = connection;

        connection = null;

        // A folder that is still on its way in this service is not opened any more, and the next service has sessions of its own.
        lastChoice++;
        ownSessions.Clear();
        lastSession = null;

        if (chat is { } view)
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

    /// <summary>
    /// A run that ends as cancelled when the application stops a service. The numbers of the sessions and of their runs start again in every
    /// service, so all three tell which run it is: another run that the same client starts in the same workspace is another one. What works
    /// in a service that does not answer has no name, and is one entry without a session and a run.
    /// </summary>
    private sealed record LostRun(ServiceConnection Service, string? Session, string? Run, string Description);
}
