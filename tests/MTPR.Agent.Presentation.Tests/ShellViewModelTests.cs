using MTPR.Agent.Client;
using MTPR.Agent.Presentation.Services;
using MTPR.Agent.Presentation.Tests.TestDoubles;

namespace MTPR.Agent.Presentation.Tests;

public sealed class ShellViewModelTests : PresentationTest
{
    private const string task = "What does the sample do?";

    private static readonly TimeSpan impatient = TimeSpan.FromMilliseconds(50);

    private readonly FakeConnector connector = new();
    private readonly FakeFolderPicker folders = new();
    private readonly List<string> stopped = [];

    // What the application asked the user before it closed.
    private readonly List<string> questions = [];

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
        commandsOf(shell).Should().Equal(false, true, false, true);

        // Nothing works in the service, so the user is asked nothing when the application closes.
        (await closeAsync(shell)).Should().BeTrue();

        stopped.Should().Equal("stopped");
        shell.State.Should().Be(ConnectionState.Closing);
        shell.Status.Should().Be("Leaving the agent service...");
        commandsOf(shell).Should().Equal(false, false, false, false);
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

        (await closeAsync(shell)).Should().BeTrue();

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

        await closeAsync(shell);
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

        await closeAsync(shell);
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

        // The run ended, so nothing is lost.
        (await closeAsync(shell)).Should().BeTrue();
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

        await closeAsync(shell);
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

        await closeAsync(shell);
    });

    [Fact]
    public Task Open_Should_CloseTheSessionThatTheApplicationOpened_WhenTheUserOpensAnotherFolder() => Ui(async () =>
    {
        var second = folder("second");
        var third = folder("third");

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

        await closeAsync(shell);
    });

    [Fact]
    public Task Browse_Should_OpenNothing_WhenTheServiceEndedWhileTheUserLookedForTheFolder() => Ui(async () =>
    {
        TaskCompletionSource ended = new();

        connector.Connections.Enqueue(() => ConnectionTo(Host, ended: ended));

        ShellViewModel shell = new(connector, folders);

        await shell.ConnectAsync();

        folders.Folder = Workspace;
        folders.WhileOpen = async () =>
        {
            ended.SetResult();
            await UntilAsync(() => shell.HasFailed, "the end of the service");
        };
        await shell.BrowseCommand.ExecuteAsync(null);

        // The path stays, so that the user can open the folder after the application connected again.
        shell.WorkspacePath.Should().Be(Workspace);
        shell.Run!.Workspace.Should().BeNull();
        shell.Problem.Should().BeNull();
        (await Other.GetSessionsAsync(Token)).Should().BeEmpty();

        // In a service that ended nothing works any more.
        (await closeAsync(shell)).Should().BeTrue();
    });

    [Fact]
    public Task Close_Should_AskBeforeTheRunOfTheApplicationIsLost() => Ui(async () =>
    {
        connector.Connections.Enqueue(() => ConnectionTo(Host, stopped: stopped));
        Models.Enqueue(new ScriptedModel(ScriptedModel.Forever));

        ShellViewModel shell = new(connector, folders);

        await shell.ConnectAsync();
        await openAsync(shell, Workspace);
        shell.Run!.TaskText = task;
        await shell.Run.StartCommand.ExecuteAsync(null);

        // No other folder is opened while a run works.
        commandsOf(shell).Should().Equal(false, false, false, true);

        // A user who says no goes on with the application and the run.
        (await closeAsync(shell, false)).Should().BeFalse();

        questions.Should().Equal(questionAbout($"the run of desktop in {Workspace}"));
        stopped.Should().BeEmpty();
        shell.State.Should().Be(ConnectionState.Connected);
        shell.Run.IsRunning.Should().BeTrue();

        (await closeAsync(shell, true)).Should().BeTrue();

        questions.Should().HaveCount(2);
        stopped.Should().Equal("stopped");
        shell.State.Should().Be(ConnectionState.Closing);
        commandsOf(shell).Should().Equal(false, false, false, false);
    });

    [Fact]
    public Task Close_Should_AskBeforeTheRunOfAnotherClientIsLost() => Ui(async () =>
    {
        connector.Connections.Enqueue(() => ConnectionTo(Host, stopped: stopped));
        Models.Enqueue(new ScriptedModel(ScriptedModel.Forever));

        ShellViewModel shell = new(connector, folders);

        await shell.ConnectAsync();
        await openAsync(shell, Workspace);

        // The other client works in a session that the application does not show, in the service that the application stops.
        var session = await Other.OpenSessionAsync(new(folder("elsewhere")), Token);
        var started = await Other.StartRunAsync(session.Id, TaskRequest.Coding(task), Token);

        shell.Run!.IsRunning.Should().BeFalse();

        (await closeAsync(shell, false)).Should().BeFalse();

        questions.Should().Equal(questionAbout($"the run of console in {session.Workspace}"));
        stopped.Should().BeEmpty();
        shell.State.Should().Be(ConnectionState.Connected);
        (await Other.GetSessionAsync(session.Id, Token)).ActiveRun.Should().Be(started.Id);

        // After the run ended nothing is lost any more, so the user is not asked again.
        await Other.StopRunAsync(session.Id, started.Id, Token);
        await EndOfRunAsync(session.Id);

        (await closeAsync(shell)).Should().BeTrue();

        stopped.Should().Equal("stopped");
    });

    [Fact]
    public Task Close_Should_AskAgainAboutARunThatStartedMeanwhile_AndNotAboutOneThatEnded() => Ui(async () =>
    {
        connector.Connections.Enqueue(() => ConnectionTo(Host, stopped: stopped));
        Models.Enqueue(new ScriptedModel(ScriptedModel.Forever));
        Models.Enqueue(new ScriptedModel(ScriptedModel.Forever));

        ShellViewModel shell = new(connector, folders);

        await shell.ConnectAsync();

        var first = await Other.OpenSessionAsync(new(folder("first")), Token);
        var second = await Other.OpenSessionAsync(new(folder("second")), Token);
        var started = await Other.StartRunAsync(first.Id, TaskRequest.Coding(task), Token);

        // The user takes a while to read a question, and the other client goes on meanwhile.
        var left = await shell.CloseAsync(async question =>
        {
            questions.Add(question);

            if (questions.Count == 1)
            {
                await Other.StartRunAsync(second.Id, TaskRequest.Coding(task), Token);
            }
            else
            {
                await Other.StopRunAsync(first.Id, started.Id, Token);
                await EndOfRunAsync(first.Id);
            }

            return true;
        });

        left.Should().BeTrue();
        questions.Should().Equal(
            questionAbout($"the run of console in {first.Workspace}"),
            questionAbout($"the run of console in {first.Workspace}", $"the run of console in {second.Workspace}"));
        stopped.Should().Equal("stopped");
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task Close_Should_AskForWhatItCannotName_WhenItsServiceDoesNotAnswer(bool silent) => Ui(async () =>
    {
        LineHandler line = new();

        connector.Connections.Enqueue(() => ConnectionTo(Host, stopped: stopped, line: line));

        ShellViewModel shell = new(connector, folders) { Patience = impatient };

        await shell.ConnectAsync();

        // The service takes the request and says nothing, or the request does not arrive.
        line.Holds = _ => silent;
        line.Cuts = _ => true;

        (await closeAsync(shell, false)).Should().BeFalse();

        questions.Should().Equal(questionAbout("any run that works there now; the service does not answer, so the application cannot name it"));
        stopped.Should().BeEmpty();

        (await closeAsync(shell, true)).Should().BeTrue();

        stopped.Should().Equal("stopped");
    });

    [Theory]
    [InlineData("/runs")]
    [InlineData("/events")]
    public Task Close_Should_AskOnceAboutARunWhoseStartWasNotReportedYet(string held) => Ui(async () =>
    {
        LineHandler line = new() { Holds = LineHandler.To(held) };

        connector.Connections.Enqueue(() => ConnectionTo(Host, stopped: stopped, line: line));
        Models.Enqueue(new ScriptedModel(ScriptedModel.Forever));

        ShellViewModel shell = new(connector, folders);

        await shell.ConnectAsync();
        await openAsync(shell, Workspace);
        shell.Run!.TaskText = task;

        // The request to start the run is still on its way, or the run works already and the event of its start is still on its way.
        shell.Run.StartCommand.Execute(null);

        if (held == "/events")
        {
            await UntilAsync(() => !shell.Run.StartCommand.IsRunning, "the answer to the start of the run");
        }

        (await Other.GetSessionsAsync(Token)).Single().Runs.Should().HaveCount(held == "/events" ? 1 : 0);
        shell.Run.IsRunning.Should().BeTrue();

        (await closeAsync(shell, true)).Should().BeTrue();

        questions.Should().Equal(questionAbout($"the run of desktop in {Workspace}"));
        stopped.Should().Equal("stopped");

        await UntilAsync(() => !shell.Run.StartCommand.IsRunning, "the end of the request");
    });

    [Fact]
    public Task Close_Should_EndTheRequestsThatStillWaitForAnAnswer() => Ui(async () =>
    {
        LineHandler line = new();

        connector.Connections.Enqueue(() => ConnectionTo(Host, started: false, line: line));

        ShellViewModel shell = new(connector, folders);

        await shell.ConnectAsync();
        line.Holds = _ => true;

        // The views start the commands and wait for nothing, so whatever a command throws would end the application.
        shell.WorkspacePath = Workspace;
        shell.OpenCommand.Execute(null);
        shell.Settings!.TestCommand.Execute(null);

        (await closeAsync(shell)).Should().BeTrue();

        await UntilAsync(() => !shell.OpenCommand.IsRunning && !shell.Settings.TestCommand.IsRunning, "the end of the requests");

        // The application left the service itself, so the connection does not count as lost.
        shell.State.Should().Be(ConnectionState.Closing);
        shell.Status.Should().Be("Leaving the agent service...");
    });

    [Fact]
    public Task Close_Should_LeaveAServiceThatTheApplicationFoundOnlyAfterwards() => Ui(async () =>
    {
        TaskCompletionSource found = new();

        connector.Search = found.Task;
        connector.Connections.Enqueue(() => ConnectionTo(Host, stopped: stopped));

        ShellViewModel shell = new(connector, folders);
        var connecting = shell.ConnectAsync();

        (await closeAsync(shell)).Should().BeTrue();

        stopped.Should().BeEmpty();

        found.SetResult();
        await connecting;

        stopped.Should().Equal("stopped");
        shell.State.Should().Be(ConnectionState.Closing);
        shell.Status.Should().Be("Leaving the agent service...");
    });

    [Fact]
    public async Task Close_Should_NeedSomebodyWhoAsksTheUser()
    {
        ShellViewModel shell = new(connector, folders);
        var act = () => shell.CloseAsync(null!);

        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact]
    public Task Connect_Should_StayWithTheServiceThatStillAnswers_SoThatNoRunIsLost() => Ui(async () =>
    {
        LineHandler line = new();

        connector.Connections.Enqueue(() => ConnectionTo(Host, stopped: stopped, line: line));
        Models.Enqueue(new ScriptedModel(ScriptedModel.Forever));

        ShellViewModel shell = new(connector, folders);

        await shell.ConnectAsync();
        await openAsync(shell, Workspace);
        shell.Run!.TaskText = task;
        await shell.Run.StartCommand.ExecuteAsync(null);
        await UntilAsync(() => shell.Run.Events.Count > 0, "the start of the run");

        var run = shell.Run;
        var settings = shell.Settings;

        // One request gets lost, and the service and its run go on.
        line.Cuts = LineHandler.To("/settings");
        await shell.ToggleSettingsCommand.ExecuteAsync(null);

        shell.Status.Should().Be("The connection to the agent service is lost. The agent service cannot be reached.");
        commandsOf(shell).Should().Equal(true, false, false, false);

        line.Cuts = _ => false;
        await shell.ConnectCommand.ExecuteAsync(null);

        shell.State.Should().Be(ConnectionState.Connected);
        shell.Status.Should().Be("Connected to the agent service that the application started.");
        shell.Run.Should().BeSameAs(run);
        shell.Settings.Should().BeSameAs(settings);
        run.IsRunning.Should().BeTrue();
        run.Workspace.Should().Be(Workspace);
        stopped.Should().BeEmpty();

        (await closeAsync(shell, true)).Should().BeTrue();
    });

    [Fact]
    public Task Connect_Should_FollowTheSessionAgain_WhenTheServiceStillAnswersAndOnlyTheEventsWereLost() => Ui(async () =>
    {
        LineHandler line = new() { Cuts = LineHandler.To("/events") };

        connector.Connections.Enqueue(() => ConnectionTo(Host, stopped: stopped, line: line));
        Models.Enqueue(new ScriptedModel(ScriptedModel.Forever));

        ShellViewModel shell = new(connector, folders);

        await shell.ConnectAsync();
        await openAsync(shell, Workspace);
        await UntilAsync(() => shell.HasFailed, "the loss of the events");

        shell.Run!.Workspace.Should().BeNull();

        // What another client does in the session meanwhile is shown afterwards.
        var session = (await Other.GetSessionsAsync(Token)).Single();

        await Other.StartRunAsync(session.Id, TaskRequest.Coding(task), Token);
        line.Cuts = _ => false;
        await shell.ConnectCommand.ExecuteAsync(null);
        await UntilAsync(() => shell.Run.IsRunning, "the run of the other client");

        shell.State.Should().Be(ConnectionState.Connected);
        shell.Run.Workspace.Should().Be(Workspace);
        (await Other.GetSessionsAsync(Token)).Should().ContainSingle().Which.Id.Should().Be(session.Id);
        stopped.Should().BeEmpty();

        // The run is not one of the application, and it works in the session that the application opened.
        (await closeAsync(shell, true)).Should().BeTrue();

        questions.Should().Equal(questionAbout($"the run of console in {Workspace}"));
    });

    [Fact]
    public Task Connect_Should_LeaveAServiceThatDoesNotAnswer() => Ui(async () =>
    {
        LineHandler line = new();
        var next = await StartAsync(OptionsOf("next"));

        connector.Connections.Enqueue(() => ConnectionTo(Host, stopped: stopped, line: line));
        connector.Connections.Enqueue(() => ConnectionTo(next));

        ShellViewModel shell = new(connector, folders) { Patience = impatient };

        await shell.ConnectAsync();

        var before = shell.Settings!;

        line.Cuts = LineHandler.To("/settings");
        await shell.ToggleSettingsCommand.ExecuteAsync(null);

        shell.HasFailed.Should().BeTrue();

        line.Holds = _ => true;
        await shell.ConnectCommand.ExecuteAsync(null);

        stopped.Should().Equal("stopped");
        shell.State.Should().Be(ConnectionState.Connected);
        shell.Settings.Should().NotBeSameAs(before);

        // What the service before still fails says nothing about the service that the application works with now.
        await before.LoadAsync();

        before.Problem.Should().Be("The client of the agent service was closed before an answer came.");
        shell.State.Should().Be(ConnectionState.Connected);

        (await closeAsync(shell)).Should().BeTrue();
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

        await closeAsync(shell);
    });

    [Fact]
    public Task Shell_Should_NotCountAServiceThatItStoppedItselfAsLost() => Ui(async () =>
    {
        TaskCompletionSource ended = new();

        connector.Connections.Enqueue(() => ConnectionTo(Host, ended: ended));

        ShellViewModel shell = new(connector, folders);

        await shell.ConnectAsync();
        await closeAsync(shell);

        ended.SetResult();
        await Task.Delay(TimeSpan.FromMilliseconds(100), Token);

        shell.State.Should().Be(ConnectionState.Closing);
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

        await closeAsync(shell);
    });

    [Fact]
    public Task Open_Should_SayThatTheConnectionIsLost_WhenTheServiceIsGone() => Ui(async () =>
    {
        var gone = await StartAsync(OptionsOf("gone"));

        connector.Connections.Enqueue(() => ConnectionTo(gone, started: false));

        ShellViewModel shell = new(connector, folders);

        await shell.ConnectAsync();
        await gone.DisposeAsync();

        shell.WorkspacePath = Workspace;
        await shell.OpenCommand.ExecuteAsync(null);

        shell.Problem.Should().Be("The agent service cannot be reached.");
        shell.State.Should().Be(ConnectionState.Failed);
        shell.Status.Should().Be("The connection to the agent service is lost. The agent service cannot be reached.");

        await closeAsync(shell);
    });

    [Fact]
    public void Shell_Should_NeedAConnectorAndAFolderPicker()
    {
        var withoutConnector = () => new ShellViewModel(null!, folders);
        var withoutFolders = () => new ShellViewModel(connector, null!);

        withoutConnector.Should().Throw<ArgumentNullException>();
        withoutFolders.Should().Throw<ArgumentNullException>();
    }

    private static string questionAbout(params string[] lost) =>
        "Closing the application stops its agent service, and what still works there ends as cancelled:\n\n"
        + string.Join('\n', lost.Select(line => "- " + line))
        + "\n\nClose the application?";

    /// <summary>
    /// Closes the application for a user who gives the answers one after the other. A question that the test expects no answer to fails the test.
    /// </summary>
    private Task<bool> closeAsync(ShellViewModel shell, params bool[] answers)
    {
        Queue<bool> remaining = new(answers);

        return shell.CloseAsync(question =>
        {
            questions.Add(question);

            return Task.FromResult(remaining.Dequeue());
        });
    }

    private string folder(string name) => Directory.CreateDirectory(Path.Combine(Root, name)).FullName;

    private static async Task openAsync(ShellViewModel shell, string folder)
    {
        shell.WorkspacePath = folder;
        await shell.OpenCommand.ExecuteAsync(null);
    }

    /// <returns>Whether the user can connect again, choose a folder, open the written folder, and show the settings.</returns>
    private static bool[] commandsOf(ShellViewModel shell) =>
        [shell.ConnectCommand.CanExecute(null), shell.BrowseCommand.CanExecute(null), shell.OpenCommand.CanExecute(null), shell.ToggleSettingsCommand.CanExecute(null)];
}
