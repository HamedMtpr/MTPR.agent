using MTPR.Agent.Client;
using MTPR.Agent.Presentation.Services;
using MTPR.Agent.Presentation.Tests.TestDoubles;

namespace MTPR.Agent.Presentation.Tests;

public sealed class ShellViewModelTests : PresentationTest
{
    private const string task = "What does the sample do?";

    private readonly FakeConnector connector = new();
    private readonly FakeFolderPicker folders = new();
    private readonly List<string> stopped = [];

    [Fact]
    public Task Connect_Should_ConnectToTheServiceThatTheApplicationStarted() => Ui(async () =>
    {
        connector.Connections.Enqueue(() => ConnectionTo(Host, stopped: stopped));

        ShellViewModel shell = new(connector, folders);

        shell.Title.Should().Be("MTPR Agent");
        shell.State.Should().Be(ConnectionState.Connecting);
        shell.IsConnecting.Should().BeTrue();
        shell.Status.Should().Be("Not connected to the agent service yet.");
        shell.Run.Should().BeNull();
        shell.Settings.Should().BeNull();
        shell.CloseQuestion.Should().BeNull();
        commandsOf(shell).Should().Equal(false, false, false, false);

        await shell.ConnectAsync();

        shell.State.Should().Be(ConnectionState.Connected);
        shell.IsConnected.Should().BeTrue();
        shell.IsConnecting.Should().BeFalse();
        shell.HasFailed.Should().BeFalse();
        shell.Status.Should().Be("Connected to the agent service that the application started.");
        shell.Run.Should().NotBeNull();
        shell.Settings!.Model.Should().Be("scripted");

        // The settings can be used, so they stay closed until the user opens them. A folder can be chosen, and a path is not written yet.
        shell.IsSettingsOpen.Should().BeFalse();
        shell.CloseQuestion.Should().BeNull();
        commandsOf(shell).Should().Equal(false, true, false, true);

        await shell.ShutdownAsync();

        stopped.Should().Equal("stopped");
    });

    [Fact]
    public Task Connect_Should_UseAServiceThatRunsAlready_AndLeaveItRunning() => Ui(async () =>
    {
        connector.Connections.Enqueue(() => ConnectionTo(Host, started: false, stopped: stopped));
        Models.Enqueue(new ScriptedModel(ScriptedModel.Forever));

        ShellViewModel shell = new(connector, folders);

        await shell.ConnectAsync();

        shell.Status.Should().Be("Connected to an agent service that was running already.");

        shell.WorkspacePath = Workspace;
        await shell.OpenCommand.ExecuteAsync(null);
        shell.Run!.TaskText = task;
        await shell.Run.StartCommand.ExecuteAsync(null);

        // The run goes on in the service without the application, so the user is asked nothing when the application closes.
        shell.Run.IsRunning.Should().BeTrue();
        shell.CloseQuestion.Should().BeNull();

        await shell.ShutdownAsync();

        (await Other.GetSessionsAsync(Token)).Should().ContainSingle().Which.ActiveRun.Should().Be("run-1");
    });

    [Fact]
    public Task Connect_Should_SayWhyNoServiceCouldBeStarted_AndTryAgainWhenTheUserAsksForIt() => Ui(async () =>
    {
        connector.Connections.Enqueue(() => throw new AgentServiceException("The agent service 'missing' cannot be started."));
        connector.Connections.Enqueue(() => ConnectionTo(Host));

        ShellViewModel shell = new(connector, folders);

        await shell.ConnectAsync();

        shell.State.Should().Be(ConnectionState.Failed);
        shell.HasFailed.Should().BeTrue();
        shell.Status.Should().Be("The agent service 'missing' cannot be started.");
        shell.Run.Should().BeNull();
        commandsOf(shell).Should().Equal(true, false, false, false);

        await shell.ConnectCommand.ExecuteAsync(null);

        shell.State.Should().Be(ConnectionState.Connected);
        commandsOf(shell).Should().Equal(false, true, false, true);

        await shell.ShutdownAsync();
    });

    [Fact]
    public Task Connect_Should_ShowTheSettingsFirst_WhenNoRunCanStartWithThem() => Ui(async () =>
    {
        var host = await StartAsync(OptionsOf("empty") with { SettingsFiles = [] });

        connector.Connections.Enqueue(() => ConnectionTo(host));

        ShellViewModel shell = new(connector, folders);

        await shell.ConnectAsync();

        shell.IsSettingsOpen.Should().BeTrue();
        shell.Settings!.SettingsProblem.Should().Contain("The setting 'model' is missing.");

        // The user closes the settings and opens them again, which reads them again from the service.
        await shell.ToggleSettingsCommand.ExecuteAsync(null);

        shell.IsSettingsOpen.Should().BeFalse();

        await ClientOf(host, "console").ChangeSettingsAsync(new() { ["model"] = "named-elsewhere" }, Token);
        await shell.ToggleSettingsCommand.ExecuteAsync(null);

        shell.IsSettingsOpen.Should().BeTrue();
        shell.Settings.Model.Should().Be("named-elsewhere");
        shell.Settings.SettingsProblem.Should().BeNull();

        await shell.ShutdownAsync();
    });

    [Fact]
    public Task Open_Should_OpenTheFolderAsAWorkspaceOfTheService_AndRunATaskInIt() => Ui(async () =>
    {
        connector.Connections.Enqueue(() => ConnectionTo(Host));
        Models.Enqueue(new ScriptedModel(ReadReadme, Answer));

        ShellViewModel shell = new(connector, folders);

        await shell.ConnectAsync();

        shell.WorkspacePath = $"  {Workspace}{Path.DirectorySeparatorChar}  ";

        shell.OpenCommand.CanExecute(null).Should().BeTrue();

        await shell.OpenCommand.ExecuteAsync(null);

        shell.Problem.Should().BeNull();
        shell.WorkspacePath.Should().Be(Workspace);
        shell.Run!.Workspace.Should().Be(Workspace);
        (await Other.GetSessionsAsync(Token)).Should().ContainSingle().Which.Workspace.Should().Be(Workspace);

        shell.Run.TaskText = task;
        await shell.Run.StartCommand.ExecuteAsync(null);
        await UntilAsync(() => shell.Run.Outcome is not null, "the end of the run");

        shell.Run.Outcome!.Summary.Should().Be(Answer);
        shell.CloseQuestion.Should().BeNull();

        await shell.ShutdownAsync();
    });

    [Fact]
    public Task Open_Should_ShowWhyTheFolderCannotBeOpened() => Ui(async () =>
    {
        connector.Connections.Enqueue(() => ConnectionTo(Host));

        ShellViewModel shell = new(connector, folders);

        await shell.ConnectAsync();

        shell.WorkspacePath = "relative";
        await shell.OpenCommand.ExecuteAsync(null);

        shell.Problem.Should().Be("'relative' is no full path of a folder.");
        shell.Run!.Workspace.Should().BeNull();

        shell.WorkspacePath = Path.Combine(Root, "missing");
        await shell.OpenCommand.ExecuteAsync(null);

        shell.Problem.Should().Contain("missing");
        shell.Run.Workspace.Should().BeNull();
        shell.State.Should().Be(ConnectionState.Connected);
        (await Other.GetSessionsAsync(Token)).Should().BeEmpty();

        shell.WorkspacePath = Workspace;
        await shell.OpenCommand.ExecuteAsync(null);

        shell.Problem.Should().BeNull();

        await shell.ShutdownAsync();
    });

    [Fact]
    public Task Browse_Should_OpenTheFolderThatTheUserChose() => Ui(async () =>
    {
        connector.Connections.Enqueue(() => ConnectionTo(Host));

        ShellViewModel shell = new(connector, folders);

        await shell.ConnectAsync();

        // A user who closes the dialog chose nothing.
        await shell.BrowseCommand.ExecuteAsync(null);

        shell.Run!.Workspace.Should().BeNull();
        shell.WorkspacePath.Should().BeEmpty();

        folders.Folder = Workspace;
        await shell.BrowseCommand.ExecuteAsync(null);

        shell.Run.Workspace.Should().Be(Workspace);
        shell.WorkspacePath.Should().Be(Workspace);
        folders.Titles.Should().Equal("Open the folder of a repository", "Open the folder of a repository");

        await shell.ShutdownAsync();
    });

    [Fact]
    public Task Open_Should_CloseTheSessionThatTheApplicationOpened_WhenTheUserOpensAnotherFolder() => Ui(async () =>
    {
        var second = Directory.CreateDirectory(Path.Combine(Root, "second")).FullName;
        var third = Directory.CreateDirectory(Path.Combine(Root, "third")).FullName;

        connector.Connections.Enqueue(() => ConnectionTo(Host));

        ShellViewModel shell = new(connector, folders);

        await shell.ConnectAsync();
        await openAsync(shell, Workspace);

        var first = (await Other.GetSessionsAsync(Token)).Single();

        // The folder that is open already is the same session, which stays open.
        await openAsync(shell, Workspace);

        (await Other.GetSessionsAsync(Token)).Should().ContainSingle().Which.Id.Should().Be(first.Id);

        // Another folder is another session, and the session of the folder before is closed.
        await openAsync(shell, second);

        (await Other.GetSessionsAsync(Token)).Should().ContainSingle().Which.Workspace.Should().Be(second);
        shell.Run!.Workspace.Should().Be(second);

        // A session that another client opened is followed and not closed, and the one of the application is closed for it.
        var other = await Other.OpenSessionAsync(new(third), Token);

        await openAsync(shell, third);

        (await Other.GetSessionsAsync(Token)).Should().ContainSingle().Which.Id.Should().Be(other.Id);

        await openAsync(shell, Workspace);

        (await Other.GetSessionsAsync(Token)).Select(session => session.Workspace).Should().BeEquivalentTo([third, Workspace]);

        // A session of the application that another client closed needs no closing.
        await Other.CloseSessionAsync((await Other.GetSessionsAsync(Token)).Single(session => session.Workspace == Workspace).Id, Token);
        await UntilAsync(() => shell.Run.Workspace is null, "the end of the session");
        await openAsync(shell, second);

        shell.Problem.Should().BeNull();
        shell.Run.Workspace.Should().Be(second);

        await shell.ShutdownAsync();
    });

    [Fact]
    public Task CloseQuestion_Should_AskBeforeTheRunOfTheApplicationIsLost() => Ui(async () =>
    {
        connector.Connections.Enqueue(() => ConnectionTo(Host, stopped: stopped));
        Models.Enqueue(new ScriptedModel(ScriptedModel.Forever));

        ShellViewModel shell = new(connector, folders);
        List<string?> changed = [];

        shell.PropertyChanged += (_, change) => changed.Add(change.PropertyName);
        await shell.ConnectAsync();
        await openAsync(shell, Workspace);

        shell.CloseQuestion.Should().BeNull();

        shell.Run!.TaskText = task;
        await shell.Run.StartCommand.ExecuteAsync(null);

        shell.CloseQuestion.Should().StartWith("A run is still working.");
        changed.Should().Contain(nameof(ShellViewModel.CloseQuestion));

        // No other folder is opened while a run works.
        commandsOf(shell).Should().Equal(false, false, false, true);

        await shell.ShutdownAsync();

        stopped.Should().Equal("stopped");
        shell.CloseQuestion.Should().BeNull();
    });

    [Fact]
    public Task Shell_Should_SayThatTheServiceEnded_AndOpenTheFolderAgainAfterItConnectedAgain() => Ui(async () =>
    {
        TaskCompletionSource ended = new();
        var next = await StartAsync(OptionsOf("next"));

        connector.Connections.Enqueue(() => ConnectionTo(Host, ended: ended, stopped: stopped));
        connector.Connections.Enqueue(() => ConnectionTo(next));

        ShellViewModel shell = new(connector, folders);

        await shell.ConnectAsync();
        await openAsync(shell, Workspace);

        ended.SetResult();
        await UntilAsync(() => shell.HasFailed, "the end of the service");

        shell.Status.Should().Be("The connection to the agent service is lost. The agent service ended.");
        commandsOf(shell).Should().Equal(true, false, false, false);

        await shell.ConnectCommand.ExecuteAsync(null);

        // The application left the service that ended, and follows the folder in the service that it connected to.
        stopped.Should().Equal("stopped");
        shell.State.Should().Be(ConnectionState.Connected);
        shell.Problem.Should().BeNull();
        shell.Run!.Workspace.Should().Be(Workspace);
        (await ClientOf(next, "console").GetSessionsAsync(Token)).Should().ContainSingle().Which.Workspace.Should().Be(Workspace);

        await shell.ShutdownAsync();
    });

    [Fact]
    public Task Shell_Should_NotCountAServiceThatItStoppedItselfAsLost() => Ui(async () =>
    {
        TaskCompletionSource ended = new();

        connector.Connections.Enqueue(() => ConnectionTo(Host, ended: ended));

        ShellViewModel shell = new(connector, folders);

        await shell.ConnectAsync();
        await shell.ShutdownAsync();

        ended.SetResult();
        await Task.Delay(TimeSpan.FromMilliseconds(100), Token);

        shell.State.Should().Be(ConnectionState.Connected);
    });

    [Fact]
    public Task Shell_Should_SayThatTheConnectionIsLost_WhenAServiceDoesNotAnswer() => Ui(async () =>
    {
        connector.Connections.Enqueue(() => ServiceConnection.ToRunning(UnreachableClient()));

        ShellViewModel shell = new(connector, folders);

        await shell.ConnectAsync();

        // The settings could not be read, which the shell shows as a lost connection.
        shell.State.Should().Be(ConnectionState.Failed);
        shell.Status.Should().Be("The connection to the agent service is lost. The agent service cannot be reached.");
        shell.IsSettingsOpen.Should().BeFalse();

        await shell.ShutdownAsync();
    });

    [Fact]
    public Task Open_Should_SayThatTheConnectionIsLost_WhenTheServiceIsGone() => Ui(async () =>
    {
        var gone = await StartAsync(OptionsOf("gone"));

        connector.Connections.Enqueue(() => ConnectionTo(gone));

        ShellViewModel shell = new(connector, folders);

        await shell.ConnectAsync();
        await gone.DisposeAsync();

        shell.WorkspacePath = Workspace;
        await shell.OpenCommand.ExecuteAsync(null);

        shell.Problem.Should().Be("The agent service cannot be reached.");
        shell.State.Should().Be(ConnectionState.Failed);
        shell.Status.Should().Be("The connection to the agent service is lost. The agent service cannot be reached.");

        await shell.ShutdownAsync();
    });

    [Fact]
    public void Shell_Should_NeedAConnectorAndAFolderPicker()
    {
        var withoutConnector = () => new ShellViewModel(null!, folders);
        var withoutFolders = () => new ShellViewModel(connector, null!);

        withoutConnector.Should().Throw<ArgumentNullException>();
        withoutFolders.Should().Throw<ArgumentNullException>();
    }

    private static async Task openAsync(ShellViewModel shell, string folder)
    {
        shell.WorkspacePath = folder;
        await shell.OpenCommand.ExecuteAsync(null);
    }

    /// <returns>Whether the user can connect again, choose a folder, open the written folder, and show the settings.</returns>
    private static bool[] commandsOf(ShellViewModel shell) =>
        [shell.ConnectCommand.CanExecute(null), shell.BrowseCommand.CanExecute(null), shell.OpenCommand.CanExecute(null), shell.ToggleSettingsCommand.CanExecute(null)];
}
