using System.Text.Json.Nodes;
using MTPR.Agent.Client;
using MTPR.Agent.Presentation.Services;
using MTPR.Agent.Presentation.Tests.TestDoubles;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Presentation.Tests;

public sealed class ShellViewModelTests : PresentationTest
{
    private const string task = "What does the sample do?";
    private const string unnamed = "any run that works there now; the service does not answer, so the application cannot name it";
    private const string connectingQuestion =
        "Connecting the application again stops its agent service, and what still works there ends as cancelled:\n\n- "
        + unnamed
        + "\n\nStop the service and connect again?";
    private const string notSaved = "What you changed here is kept until you save it or close the settings.";

    private static readonly TimeSpan impatient = TimeSpan.FromMilliseconds(50);

    private readonly FakeConnector connector = new();
    private readonly FakeFolderPicker folders = new();
    private readonly FakeConfirmation confirmation = new();
    private readonly List<string> stopped = [];

    [Fact]
    public Task Connect_Should_ConnectToTheServiceThatTheApplicationStarted() => Ui(async () =>
    {
        connector.Connections.Enqueue(() => ConnectionTo(Host, stopped: stopped));

        ShellViewModel shell = new(connector, folders, confirmation);

        shell.Title.Should().Be("MTPR Agent");
        shell.State.Should().Be(ConnectionState.Connecting);
        shell.IsConnecting.Should().BeTrue();
        shell.Status.Should().Be("Not connected to the agent service yet.");
        shell.Chat.Should().BeNull();
        shell.Settings.Should().BeNull();
        commandsOf(shell).Should().Equal(false, false, false, false);

        await shell.ConnectAsync();

        shell.State.Should().Be(ConnectionState.Connected);
        shell.IsConnected.Should().BeTrue();
        shell.IsConnecting.Should().BeFalse();
        shell.HasFailed.Should().BeFalse();
        shell.Status.Should().Be("Connected to the agent service that the application started.");
        shell.Chat.Should().NotBeNull();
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

        ShellViewModel shell = new(connector, folders, confirmation);

        await shell.ConnectAsync();

        shell.Status.Should().Be("Connected to an agent service that was running already.");

        shell.WorkspacePath = Workspace;
        await shell.OpenCommand.ExecuteAsync(null);
        shell.Chat!.MessageText = task;
        await shell.Chat.SendCommand.ExecuteAsync(null);

        // The run goes on in the service without the application, so the user is asked nothing when the application closes.
        shell.Chat.IsRunning.Should().BeTrue();

        (await closeAsync(shell)).Should().BeTrue();

        (await Other.GetSessionsAsync(Token)).Should().ContainSingle().Which.ActiveRun.Should().Be("run-1");
    });

    [Fact]
    public Task Connect_Should_SayWhyNoServiceCouldBeStarted_AndTryAgainWhenTheUserAsksForIt() => Ui(async () =>
    {
        connector.Connections.Enqueue(() => throw new AgentServiceException("The agent service 'missing' cannot be started."));
        connector.Connections.Enqueue(() => ConnectionTo(Host));

        ShellViewModel shell = new(connector, folders, confirmation);

        await shell.ConnectAsync();

        shell.State.Should().Be(ConnectionState.Failed);
        shell.HasFailed.Should().BeTrue();
        shell.Status.Should().Be("The agent service 'missing' cannot be started.");
        shell.Chat.Should().BeNull();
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

        ShellViewModel shell = new(connector, folders, confirmation);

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
    public Task Settings_Should_StayAsTheyAre_UntilTheServiceAnswered() => Ui(async () =>
    {
        LineHandler line = new();

        connector.Connections.Enqueue(() => ConnectionTo(Host, line: line));

        ShellViewModel shell = new(connector, folders, confirmation);
        var (asking, asked) = line.Hold(LineHandler.To("/providers"));
        var connecting = shell.ConnectAsync();

        await asking.WaitAsync(LongestWait, Token);

        // The application is connected, and reads the settings. The user can choose a folder meanwhile.
        commandsOf(shell).Should().Equal(false, true, false, false);

        asked.SetResult();
        await connecting;

        commandsOf(shell).Should().Equal(false, true, false, true);

        await shell.ToggleSettingsCommand.ExecuteAsync(null);
        shell.Settings!.Address = "no address";

        var (leaving, going) = line.Hold(LineHandler.To("/provider"));
        var saving = shell.Settings.SaveCommand.ExecuteAsync(null);

        await leaving.WaitAsync(LongestWait, Token);

        // The user would not see what the service refuses in settings that are closed.
        commandsOf(shell).Should().Equal(false, true, false, false);

        going.SetResult();
        await saving;

        shell.IsSettingsOpen.Should().BeTrue();
        shell.Settings.Problem.Should().Be("The address 'no address' is no address of a service on HTTP or HTTPS.");
        shell.Settings.Address.Should().Be("no address");
        commandsOf(shell).Should().Equal(false, true, false, true);

        // The user gives it up, and finds what the service has when he opens the settings another time.
        await shell.ToggleSettingsCommand.ExecuteAsync(null);
        await shell.ToggleSettingsCommand.ExecuteAsync(null);

        shell.IsSettingsOpen.Should().BeTrue();
        shell.Settings.Address.Should().Be("http://127.0.0.1:9/gapgpt/v1/");
        shell.Settings.Problem.Should().BeNull();
        shell.Settings.Notice.Should().BeNull();

        await closeAsync(shell);
    });

    [Fact]
    public Task Open_Should_OpenTheFolderAsAWorkspaceOfTheService_AndRunATaskInIt() => Ui(async () =>
    {
        connector.Connections.Enqueue(() => ConnectionTo(Host));
        Models.Enqueue(new ScriptedModel(ReadReadme, Answer));

        ShellViewModel shell = new(connector, folders, confirmation);

        await shell.ConnectAsync();

        shell.WorkspacePath = $"  {Workspace}{Path.DirectorySeparatorChar}  ";

        shell.OpenCommand.CanExecute(null).Should().BeTrue();

        await shell.OpenCommand.ExecuteAsync(null);

        shell.Problem.Should().BeNull();
        shell.WorkspacePath.Should().Be(Workspace);
        shell.Chat!.Workspace.Should().Be(Workspace);
        (await Other.GetSessionsAsync(Token)).Should().ContainSingle().Which.Workspace.Should().Be(Workspace);

        shell.Chat.MessageText = task;
        await shell.Chat.SendCommand.ExecuteAsync(null);
        await UntilAsync(() => shell.Chat.Turns is [{ Outcome: not null }], "the end of the run");

        shell.Chat.Turns[0].Outcome!.Summary.Should().Be(Answer);

        // The run ended, so nothing is lost.
        (await closeAsync(shell)).Should().BeTrue();
    });

    [Fact]
    public Task Open_Should_ShowWhyTheFolderCannotBeOpened() => Ui(async () =>
    {
        connector.Connections.Enqueue(() => ConnectionTo(Host));

        ShellViewModel shell = new(connector, folders, confirmation);

        await shell.ConnectAsync();

        shell.WorkspacePath = "relative";
        await shell.OpenCommand.ExecuteAsync(null);

        shell.Problem.Should().Be("'relative' is no full path of a folder.");
        shell.Chat!.Workspace.Should().BeNull();

        shell.WorkspacePath = Path.Combine(Root, "missing");
        await shell.OpenCommand.ExecuteAsync(null);

        shell.Problem.Should().Contain("missing");
        shell.Chat.Workspace.Should().BeNull();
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

        ShellViewModel shell = new(connector, folders, confirmation);

        await shell.ConnectAsync();

        // A user who closes the dialog chose nothing.
        await shell.BrowseCommand.ExecuteAsync(null);

        shell.Chat!.Workspace.Should().BeNull();
        shell.WorkspacePath.Should().BeEmpty();

        folders.Folder = Workspace;
        await shell.BrowseCommand.ExecuteAsync(null);

        shell.Chat.Workspace.Should().Be(Workspace);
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

        ShellViewModel shell = new(connector, folders, confirmation);

        await shell.ConnectAsync();
        await openAsync(shell, Workspace);

        var first = (await Other.GetSessionsAsync(Token)).Single();

        // The folder that is open already is the same session, which stays open.
        await openAsync(shell, Workspace);

        (await Other.GetSessionsAsync(Token)).Should().ContainSingle().Which.Id.Should().Be(first.Id);

        // Another folder is another session, and the session of the folder before is closed.
        await openAsync(shell, second);

        (await Other.GetSessionsAsync(Token)).Should().ContainSingle().Which.Workspace.Should().Be(second);
        shell.Chat!.Workspace.Should().Be(second);

        // A session that another client opened is followed and not closed, and the one of the application is closed for it.
        var other = await Other.OpenSessionAsync(new(third), Token);

        await openAsync(shell, third);

        (await Other.GetSessionsAsync(Token)).Should().ContainSingle().Which.Id.Should().Be(other.Id);

        await openAsync(shell, Workspace);

        (await Other.GetSessionsAsync(Token)).Select(session => session.Workspace).Should().BeEquivalentTo([third, Workspace]);

        // A session of the application that another client closed needs no closing.
        await Other.CloseSessionAsync((await Other.GetSessionsAsync(Token)).Single(session => session.Workspace == Workspace).Id, Token);
        await UntilAsync(() => shell.Chat.Workspace is null, "the end of the session");
        await openAsync(shell, second);

        shell.Problem.Should().BeNull();
        shell.Chat.Workspace.Should().Be(second);

        await closeAsync(shell);
    });

    [Fact]
    public Task Open_Should_KeepTheSessionBefore_WhenSomethingWasSaidInIt_AndShowItAgain() => Ui(async () =>
    {
        var second = folder("second");

        connector.Connections.Enqueue(() => ConnectionTo(Host));
        Models.Enqueue(new ScriptedModel(Answer));

        ShellViewModel shell = new(connector, folders, confirmation);

        await shell.ConnectAsync();
        await openAsync(shell, Workspace);
        shell.Chat!.MessageText = task;
        await shell.Chat.SendCommand.ExecuteAsync(null);
        await UntilAsync(() => shell.Chat.Turns is [{ Outcome: not null }], "the answer");

        // The conversation would end with its session, so the session stays open.
        await openAsync(shell, second);

        shell.Chat.Workspace.Should().Be(second);
        shell.Chat.Turns.Should().BeEmpty();
        (await Other.GetSessionsAsync(Token)).Select(session => session.Workspace).Should().BeEquivalentTo([Workspace, second]);

        await openAsync(shell, Workspace);
        await UntilAsync(() => shell.Chat.Turns is [{ Outcome: not null }], "the conversation of the first folder");

        shell.Chat.Turns[0].Text.Should().Be(task);
        shell.Chat.HasConversation.Should().BeTrue();

        // Nothing was said in the second folder, so its session is closed.
        (await Other.GetSessionsAsync(Token)).Should().ContainSingle().Which.Workspace.Should().Be(Workspace);

        await closeAsync(shell);
    });

    [Fact]
    public Task Open_Should_TellTwoFoldersApart_WhosePathsDifferOnlyInTheirCase() => Ui(async () =>
    {
        var (upper, lower) = await TestDirectory.CreateTwinsAsync(Path.Combine(Root, "twins"), Token);

        connector.Connections.Enqueue(() => ConnectionTo(Host));
        Models.Enqueue(new ScriptedModel(Answer));

        ShellViewModel shell = new(connector, folders, confirmation);

        await shell.ConnectAsync();
        await openAsync(shell, upper);

        // The first folder gets a mode of the permissions, a limit and a conversation.
        var settings = shell.Chat!.Settings!;

        settings.Permission = settings.Permissions[1];
        await settings.ChooseCommand.ExecutionTask!;
        settings.Limits[3].Text = "7";
        await settings.ApplyCommand.ExecuteAsync(null);
        shell.Chat.MessageText = task;
        await shell.Chat.SendCommand.ExecuteAsync(null);
        await UntilAsync(() => shell.Chat.Turns is [{ Outcome: not null }], "the answer");

        // The second one is another repository, so it has nothing of the first.
        await openAsync(shell, lower);

        shell.Problem.Should().BeNull();
        shell.WorkspacePath.Should().Be(lower);
        shell.Chat.Workspace.Should().Be(lower);
        shell.Chat.Turns.Should().BeEmpty();
        shell.Chat.Settings!.Permission!.Title.Should().Be("Read only");
        shell.Chat.Settings.Summary.Should().Be("No limits");
        (await Other.GetSessionsAsync(Token)).Select(session => session.Workspace).Should().Equal(upper, lower);

        // The first one is as the user left it.
        await openAsync(shell, upper);
        await UntilAsync(() => shell.Chat.Turns is [{ Outcome: not null }], "the conversation of the first folder");

        shell.WorkspacePath.Should().Be(upper);
        shell.Chat.Turns[0].Text.Should().Be(task);
        shell.Chat.Settings.Permission!.Title.Should().Be("Automatic");
        shell.Chat.Settings.Summary.Should().Be("7 tool calls");

        await closeAsync(shell);
    });

    [Fact]
    public Task Open_Should_FollowTheSessionThatIsOpenOnTheFolder_WhateverPathLeadsToIt() => Ui(async () =>
    {
        var link = Path.Combine(Root, "link");
        var second = folder("second");

        await DirectoryLink.CreateAsync(link, Workspace, Token);
        connector.Connections.Enqueue(() => ConnectionTo(Host));

        ShellViewModel shell = new(connector, folders, confirmation);

        await shell.ConnectAsync();
        await openAsync(shell, Workspace);

        var own = (await Other.GetSessionsAsync(Token)).Single();

        // The folder is open already, so the application stays in its session, and shows the path that the session was opened with.
        await openAsync(shell, link);

        shell.Problem.Should().BeNull();
        shell.WorkspacePath.Should().Be(Workspace);
        shell.Chat!.Workspace.Should().Be(Workspace);
        (await Other.GetSessionsAsync(Token)).Should().ContainSingle().Which.Id.Should().Be(own.Id);

        // It is still the session of the application, so it is closed for another folder.
        await openAsync(shell, second);

        (await Other.GetSessionsAsync(Token)).Should().ContainSingle().Which.Workspace.Should().Be(second);

        // The session that another client has on the folder is followed as well, and stays open when the application leaves it.
        var other = await Other.OpenSessionAsync(new(Workspace), Token);

        await openAsync(shell, link);

        shell.Problem.Should().BeNull();
        shell.Chat.Workspace.Should().Be(Workspace);
        (await Other.GetSessionsAsync(Token)).Should().ContainSingle().Which.Id.Should().Be(other.Id);

        await openAsync(shell, second);

        (await Other.GetSessionsAsync(Token)).Select(session => session.Workspace).Should().Equal(Workspace, second);

        await closeAsync(shell);
    });

    [Fact]
    public Task Settings_Should_BeReadAgainForTheSession_WhenThoseOfTheServiceAreSaved() => Ui(async () =>
    {
        connector.Connections.Enqueue(() => ConnectionTo(Host));

        ShellViewModel shell = new(connector, folders, confirmation);

        await shell.ConnectAsync();

        // Without an open folder there is no session whose settings could be read again.
        await shell.Settings!.SaveCommand.ExecuteAsync(null);

        shell.Settings.Problem.Should().BeNull();

        await openAsync(shell, Workspace);

        shell.Chat!.Settings!.Summary.Should().Be("No limits");

        // Another client sets a limit for all sessions, and the user of the application saves the model.
        await Other.ChangeSettingsAsync(JsonNode.Parse("""{ "limits": { "maxModelCalls": 12 } }""")!.AsObject(), Token);
        await shell.Settings.SaveCommand.ExecuteAsync(null);

        shell.Settings.Problem.Should().BeNull();
        shell.Chat.Settings.Summary.Should().Be("12 model calls");

        await closeAsync(shell);
    });

    [Fact]
    public Task Send_Should_WaitForTheSettingsThatTheUserSavedBefore() => Ui(async () =>
    {
        TaskCompletionSource release = new();
        LineHandler line = new() { Release = release.Task };
        List<string> asked = [];

        connector.Connections.Enqueue(() => ConnectionTo(Host, line: line));
        Models.Enqueue(new ScriptedModel(Answer));

        ShellViewModel shell = new(connector, folders, confirmation);

        await shell.ConnectAsync();
        await openAsync(shell, Workspace);

        // The user saves another model and sends the message at once, while the settings are still on their way.
        line.Holds = request =>
        {
            asked.Add($"{request.Method} {request.RequestUri!.AbsolutePath}");

            return request.Method == HttpMethod.Patch;
        };
        shell.Settings!.Model = "other";
        shell.Chat!.MessageText = task;

        var saving = shell.Settings.SaveCommand.ExecuteAsync(null);
        var sending = shell.Chat.SendCommand.ExecuteAsync(null);

        asked.Should().Equal("PATCH /v1/settings");

        release.SetResult();
        await saving;
        await sending;

        // The application reads the settings again after the service took them, and the message leaves only then.
        asked.Should().Contain("GET /v1/settings");
        asked.FindIndex(request => request.EndsWith("/runs", StringComparison.Ordinal)).Should().BeGreaterThan(asked.IndexOf("GET /v1/settings"));

        await UntilAsync(() => shell.Chat.Turns is [{ Outcome: not null }], "the end of the run");
        await closeAsync(shell);
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task Send_Should_NeedTheSettingsInTheService_AndNotTheirRefresh(bool isRefresh) => Ui(async () =>
    {
        LineHandler line = new();

        connector.Connections.Enqueue(() => ConnectionTo(Host, line: line));

        ShellViewModel shell = new(connector, folders, confirmation);

        await shell.ConnectAsync();
        await openAsync(shell, Workspace);

        // The user saves another model and sends the message at once. The service takes the model, and one answer is lost: the one to the
        // change, or the one that describes the service afterwards.
        var (leaving, going) = line.Hold(LineHandler.Changing("/v1/settings"));

        shell.Settings!.Model = "other";
        shell.Chat!.MessageText = task;

        var saving = shell.Settings.SaveCommand.ExecuteAsync(null);
        var sending = shell.Chat.SendCommand.ExecuteAsync(null);

        await leaving.WaitAsync(LongestWait, Token);

        if (isRefresh)
        {
            Models.Enqueue(new ScriptedModel(Answer));
            line.Cuts = LineHandler.Reading("/service");
        }
        else
        {
            line.Loses = LineHandler.Changing("/v1/settings");
        }

        going.SetResult();
        await saving;
        await sending;

        (await Other.GetServiceAsync(Token)).Model.Should().Be("other");
        shell.HasFailed.Should().BeTrue();

        var runs = (await Other.GetSessionAsync((await Other.GetSessionsAsync(Token)).Single().Id, Token)).Runs;

        if (isRefresh)
        {
            // The run works with the model that the service has, so nothing keeps the message back.
            shell.Chat.Problem.Should().BeNull();
            runs.Should().ContainSingle();
            await UntilAsync(() => shell.Chat.Turns is [{ Outcome: not null }], "the end of the run");
        }
        else
        {
            shell.Chat.Problem.Should().Be(
                "The message was not sent, because the service did not confirm the settings that were changed before it. The agent service cannot be reached.");
            shell.Chat.MessageText.Should().Be(task);
            runs.Should().BeEmpty();
        }

        await closeAsync(shell);
    });

    [Fact]
    public Task Open_Should_KeepTheSessionBefore_WhenAnotherClientWorksInIt() => Ui(async () =>
    {
        LineHandler line = new() { Holds = LineHandler.To("/events") };

        connector.Connections.Enqueue(() => ConnectionTo(Host, line: line));
        Models.Enqueue(new ScriptedModel(ScriptedModel.Forever));

        ShellViewModel shell = new(connector, folders, confirmation);

        await shell.ConnectAsync();
        await openAsync(shell, Workspace);

        // Another client starts a run in the session of the application, and the event of its start is still on its way.
        var session = (await Other.GetSessionsAsync(Token)).Single();

        await Other.StartRunAsync(session.Id, TaskRequest.Coding(task), Token);

        shell.Chat!.IsRunning.Should().BeFalse();

        await openAsync(shell, folder("second"));

        shell.Problem.Should().BeNull();
        shell.Chat.Workspace.Should().Be(folder("second"));
        (await Other.GetSessionAsync(session.Id, Token)).ActiveRun.Should().Be("run-1");

        (await closeAsync(shell, true)).Should().BeTrue();

        confirmation.Questions.Should().Equal(closingQuestion($"run-1 of console in {Workspace}"));
    });

    [Fact]
    public Task Open_Should_KeepTheUserInTheFolder_WhenARunWorksThereAlready() => Ui(async () =>
    {
        LineHandler line = new();
        var (_, going) = line.Hold(LineHandler.To("/events"));

        connector.Connections.Enqueue(() => ConnectionTo(Host, line: line));

        ShellViewModel shell = new(connector, folders, confirmation);

        await shell.ConnectAsync();
        await startAsync(Other, Workspace);

        bool? canBrowse = null;

        shell.BrowseCommand.CanExecuteChanged += (_, _) => canBrowse = shell.BrowseCommand.CanExecute(null);

        await openAsync(shell, Workspace);
        shell.Chat!.MessageText = task;

        // No event of the session came yet, and the window offers all the same only what is possible while the run works.
        shell.Chat.Turns.Should().BeEmpty();
        shell.Chat.IsRunning.Should().BeTrue();
        shell.Chat.SendCommand.CanExecute(null).Should().BeFalse();
        shell.Chat.StopCommand.CanExecute(null).Should().BeTrue();
        commandsOf(shell).Should().Equal(false, false, false, true);
        canBrowse.Should().BeFalse();

        await shell.Chat.StopCommand.ExecuteAsync(null);
        going.SetResult();
        await UntilAsync(() => !shell.Chat.IsRunning, "the end of the run");

        shell.Chat.Turns.Should().ContainSingle().Which.Outcome!.Title.Should().StartWith("Cancelled after");
        shell.Chat.SendCommand.CanExecute(null).Should().BeTrue();
        commandsOf(shell).Should().Equal(false, true, true, true);
        canBrowse.Should().BeTrue();

        await closeAsync(shell);
    });

    [Fact]
    public Task Open_Should_KeepTheSessionBefore_WhenAnotherClientStartsARunBeforeItIsClosed() => Ui(async () =>
    {
        TaskCompletionSource asked = new();
        TaskCompletionSource release = new();
        LineHandler line = new() { Release = release.Task };
        var second = folder("second");

        connector.Connections.Enqueue(() => ConnectionTo(Host, line: line));
        Models.Enqueue(new ScriptedModel(ScriptedModel.Forever));

        ShellViewModel shell = new(connector, folders, confirmation);

        await shell.ConnectAsync();
        await openAsync(shell, Workspace);

        var session = (await Other.GetSessionsAsync(Token)).Single();

        // The application asks for the end of the session in which nothing was said, and the request is still on its way.
        line.Holds = request =>
        {
            if (request.Method == HttpMethod.Get || !request.RequestUri!.AbsolutePath.StartsWith($"/v1/sessions/{session.Id}", StringComparison.Ordinal))
            {
                return false;
            }

            asked.SetResult();

            return true;
        };

        var opening = openAsync(shell, second);

        await asked.Task.WaitAsync(LongestWait, Token);

        // Another client starts a run in the session at this moment, and then the request arrives.
        await Other.StartRunAsync(session.Id, TaskRequest.Coding(task), Token);
        release.SetResult();
        await opening;

        (await Other.GetSessionAsync(session.Id, Token)).ActiveRun.Should().Be("run-1");
        shell.Problem.Should().BeNull();
        shell.WorkspacePath.Should().Be(second);
        shell.Chat!.Workspace.Should().Be(second);

        (await closeAsync(shell, true)).Should().BeTrue();

        confirmation.Questions.Should().Equal(closingQuestion($"run-1 of console in {Workspace}"));
    });

    [Fact]
    public Task Open_Should_KeepTheSessionBefore_WhenTheUserChoseSettingsForIt() => Ui(async () =>
    {
        TaskCompletionSource release = new();
        LineHandler line = new() { Holds = request => request.Method == HttpMethod.Patch, Release = release.Task };
        var second = folder("second");

        connector.Connections.Enqueue(() => ConnectionTo(Host, line: line));

        ShellViewModel shell = new(connector, folders, confirmation);

        await shell.ConnectAsync();
        await openAsync(shell, Workspace);

        // The user chooses a mode of the permissions and opens another folder at once, while the choice is still on its way.
        shell.Chat!.Settings!.Permission = shell.Chat.Settings.Permissions[1];

        var opening = openAsync(shell, second);

        await UntilAsync(() => shell.Chat.Workspace == second, "the second folder");
        release.SetResult();
        await opening;

        // The choice would end with its session, so the session stays open although nothing was said in it.
        shell.Problem.Should().BeNull();
        (await Other.GetSessionsAsync(Token)).Select(session => session.Workspace).Should().Equal(Workspace, second);

        await openAsync(shell, Workspace);

        shell.Problem.Should().BeNull();
        shell.Chat.Settings.Permission!.Title.Should().Be("Automatic");
        (await Other.GetSessionsAsync(Token)).Should().ContainSingle().Which.Workspace.Should().Be(Workspace);

        await closeAsync(shell);
    });

    [Fact]
    public Task Open_Should_KeepTheSessionBefore_WhenTheUserWentBackToItMeanwhile() => Ui(async () =>
    {
        TaskCompletionSource release = new();
        LineHandler line = new() { Release = release.Task };
        var second = folder("second");

        connector.Connections.Enqueue(() => ConnectionTo(Host, line: line));

        ShellViewModel shell = new(connector, folders, confirmation);

        await shell.ConnectAsync();
        await openAsync(shell, Workspace);

        var first = (await Other.GetSessionsAsync(Token)).Single();

        // The settings of the second folder are still on their way when the user goes back to the first one.
        line.Holds = LineHandler.To("/settings");

        var opening = openAsync(shell, second);

        await UntilAsync(() => shell.Chat!.Workspace == second, "the second folder");
        folders.Folder = Workspace;

        var goingBack = shell.BrowseCommand.ExecuteAsync(null);

        await UntilAsync(() => shell.Chat!.Workspace == Workspace, "the first folder again");
        release.SetResult();
        await opening;
        await goingBack;

        // Nobody used either session, and only the one is closed that the application does not show any more.
        shell.Problem.Should().BeNull();
        shell.WorkspacePath.Should().Be(Workspace);
        shell.Chat!.Workspace.Should().Be(Workspace);
        (await Other.GetSessionsAsync(Token)).Should().ContainSingle().Which.Id.Should().Be(first.Id);

        await closeAsync(shell);
    });

    [Fact]
    public Task Open_Should_LeaveTheSessionBeforeOpen_WhenAServiceOfAnEarlierVersionCannotDecideAboutIt() => Ui(async () =>
    {
        var second = folder("second");
        LineHandler line = new() { Leads = address => address.AbsolutePath.EndsWith("/release", StringComparison.Ordinal) ? new(address, "/v1/unknown") : address };

        connector.Connections.Enqueue(() => ConnectionTo(Host, line: line));

        ShellViewModel shell = new(connector, folders, confirmation);

        await shell.ConnectAsync();
        await openAsync(shell, Workspace);
        await openAsync(shell, second);

        // The folder is opened without a word about it. The empty session ends with the service.
        shell.Problem.Should().BeNull();
        shell.IsConnected.Should().BeTrue();
        shell.Chat!.Workspace.Should().Be(second);
        (await Other.GetSessionsAsync(Token)).Select(session => session.Workspace).Should().Equal(Workspace, second);

        await closeAsync(shell);
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Open_Should_StayWithTheFolderThatTheUserChoseLast_WhenTheServiceFindsTheOneBeforeItLater(bool works) => Ui(async () =>
    {
        LineHandler line = new();

        await AskBeforeReadingAsync();
        connector.Connections.Enqueue(() => ConnectionTo(Host, line: line));
        Models.Enqueue(new ScriptedModel(ReadReadme, Answer));

        ShellViewModel shell = new(connector, folders, confirmation);

        await shell.ConnectAsync();

        // The first folder is on a drive that is slow to answer, so the user opens another one.
        var (opening, found) = openSlowly(line, () => openAsync(shell, folder("slow")));

        await browseAsync(shell, Workspace);

        shell.Chat!.Workspace.Should().Be(Workspace);

        if (works)
        {
            shell.Chat.MessageText = task;
            await shell.Chat.SendCommand.ExecuteAsync(null);
            await UntilAsync(() => shell.Chat.Approvals.Count == 1, "the request for approval");
        }

        found.SetResult();
        await opening;

        // The window stays where the user is, and the session that nobody needs is closed again.
        shell.Problem.Should().BeNull();
        shell.WorkspacePath.Should().Be(Workspace);
        shell.Chat.Workspace.Should().Be(Workspace);
        (await Other.GetSessionsAsync(Token)).Should().ContainSingle().Which.Workspace.Should().Be(Workspace);

        if (works)
        {
            await shell.Chat.Approvals[0].ApproveCommand.ExecuteAsync(null);
            await UntilAsync(() => shell.Chat.Turns is [{ Outcome: not null }], "the end of the run");

            shell.Chat.Turns[0].Outcome!.Summary.Should().Be(Answer);
        }

        await closeAsync(shell);
    });

    [Fact]
    public Task Open_Should_ShowTheFolderThatTheUserChoseLast_WhenTheServiceFindsBothAtOnce() => Ui(async () =>
    {
        TaskCompletionSource found = new();
        LineHandler line = new() { Release = found.Task };

        connector.Connections.Enqueue(() => ConnectionTo(Host, line: line));

        ShellViewModel shell = new(connector, folders, confirmation);

        await shell.ConnectAsync();
        await openAsync(shell, folder("first"));

        line.Holds = LineHandler.To("/sessions");

        var opening = openAsync(shell, folder("second"));
        var browsing = browseAsync(shell, Workspace);

        found.SetResult();
        await opening;
        await browsing;

        shell.Problem.Should().BeNull();
        shell.WorkspacePath.Should().Be(Workspace);
        shell.Chat!.Workspace.Should().Be(Workspace);
        (await Other.GetSessionsAsync(Token)).Should().ContainSingle().Which.Workspace.Should().Be(Workspace);
        commandsOf(shell).Should().Equal(false, true, true, true);

        await closeAsync(shell);
    });

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(false, true)]
    public Task Open_Should_StayInOneSession_WhenTheUserOpensTheSameFolderTwice(bool inOrder, bool isAnswered) => Ui(async () =>
    {
        LineHandler line = new() { HoldsAnswers = isAnswered };
        var second = folder("second");

        connector.Connections.Enqueue(() => ConnectionTo(Host, line: line));

        ShellViewModel shell = new(connector, folders, confirmation);

        await shell.ConnectAsync();

        // The service opens the session for the request that arrives first, and finds it for the other one.
        var first = openSlowly(line, () => openAsync(shell, Workspace));

        await UntilAsync(() => line.Held == 1, "the folder on its way");

        var again = openSlowly(line, () => browseAsync(shell, Workspace));

        // When both answers are on their way, the session must not be given up after the first one, because the other one names it as well.
        await UntilAsync(() => line.Held == 2, "the same folder on its way again");
        await arriveAsync(inOrder, first, again);

        shell.Problem.Should().BeNull();
        shell.Chat!.Workspace.Should().Be(Workspace);
        (await Other.GetSessionsAsync(Token)).Should().ContainSingle().Which.Workspace.Should().Be(Workspace);

        // It is a session of the application either way, so it is closed for another folder.
        await openAsync(shell, second);

        (await Other.GetSessionsAsync(Token)).Should().ContainSingle().Which.Workspace.Should().Be(second);

        await closeAsync(shell);
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task Open_Should_KeepTheSessionBefore_WhenTheUserGoesBackToItBeforeTheOtherFolderIsFound(bool inOrder) => Ui(async () =>
    {
        LineHandler line = new();

        connector.Connections.Enqueue(() => ConnectionTo(Host, line: line));

        ShellViewModel shell = new(connector, folders, confirmation);

        await shell.ConnectAsync();
        await openAsync(shell, Workspace);

        var first = (await Other.GetSessionsAsync(Token)).Single();

        await arriveAsync(inOrder, openSlowly(line, () => openAsync(shell, folder("second"))), openSlowly(line, () => browseAsync(shell, Workspace)));

        shell.Problem.Should().BeNull();
        shell.WorkspacePath.Should().Be(Workspace);
        shell.Chat!.Workspace.Should().Be(Workspace);
        (await Other.GetSessionsAsync(Token)).Should().ContainSingle().Which.Id.Should().Be(first.Id);

        await closeAsync(shell);
    });

    [Fact]
    public Task Open_Should_WaitUntilTheSessionBeforeIsGivenUp_WhenTheUserGoesBackToItsFolder() => Ui(async () =>
    {
        TaskCompletionSource released = new();
        LineHandler line = new() { Holds = LineHandler.To("/release"), Release = released.Task };

        connector.Connections.Enqueue(() => ConnectionTo(Host, line: line));

        ShellViewModel shell = new(connector, folders, confirmation);

        await shell.ConnectAsync();
        await openAsync(shell, Workspace);

        var opening = openAsync(shell, folder("second"));

        await UntilAsync(() => line.Changes[^1].EndsWith("/release", StringComparison.Ordinal), "the request to give up the session of the first folder");

        var requests = line.Changes.Count;
        var goingBack = browseAsync(shell, Workspace);

        // The service would find the session that it closes a moment later, and the window would show a folder that is not open any more.
        line.Changes.Should().HaveCount(requests);

        released.SetResult();
        await opening;
        await goingBack;

        shell.Problem.Should().BeNull();
        shell.Chat!.Workspace.Should().Be(Workspace);
        (await Other.GetSessionsAsync(Token)).Should().ContainSingle().Which.Workspace.Should().Be(Workspace);

        // Every session is given up once.
        line.Changes.Where(change => change.EndsWith("/release", StringComparison.Ordinal)).Should().Equal(
            "POST /v1/sessions/session-1/release", "POST /v1/sessions/session-2/release");

        await closeAsync(shell);
    });

    [Fact]
    public Task Open_Should_StayInTheFolder_WhenARunStartsThereBeforeTheOtherFolderIsFound() => Ui(async () =>
    {
        LineHandler line = new();
        var second = folder("second");

        connector.Connections.Enqueue(() => ConnectionTo(Host, line: line));
        Models.Enqueue(new ScriptedModel(ScriptedModel.Forever));

        ShellViewModel shell = new(connector, folders, confirmation);

        await shell.ConnectAsync();
        await openAsync(shell, Workspace);

        // The other folder takes its time, and the user goes on in this one meanwhile.
        var (opening, found) = openSlowly(line, () => openAsync(shell, second));

        shell.Chat!.MessageText = task;
        await shell.Chat.SendCommand.ExecuteAsync(null);
        found.SetResult();
        await opening;

        // In the other folder the user would neither see what the run does nor what it asks.
        shell.Problem.Should().Be($"A run works in '{Workspace}' now, so '{second}' was not opened. Open it when the run has ended.");
        shell.Chat.Workspace.Should().Be(Workspace);
        shell.Chat.IsRunning.Should().BeTrue();
        (await Other.GetSessionsAsync(Token)).Should().ContainSingle().Which.Workspace.Should().Be(Workspace);

        await UntilAsync(() => shell.Chat.StopCommand.CanExecute(null), "the start of the run");
        await shell.Chat.StopCommand.ExecuteAsync(null);
        await UntilAsync(() => !shell.Chat.IsRunning, "the end of the run");

        // The path is still in its field, so the user opens the folder with the button beside it.
        shell.WorkspacePath.Should().Be(second);

        await shell.OpenCommand.ExecuteAsync(null);

        shell.Problem.Should().BeNull();
        shell.Chat.Workspace.Should().Be(second);

        await closeAsync(shell);
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task Open_Should_SayNothingAboutAFolder_ThatTheUserDoesNotWaitForAnyMore(bool arrives) => Ui(async () =>
    {
        LineHandler line = new();

        connector.Connections.Enqueue(() => ConnectionTo(Host, line: line));

        ShellViewModel shell = new(connector, folders, confirmation);

        await shell.ConnectAsync();

        var (opening, answered) = openSlowly(line, () => openAsync(shell, Path.Combine(Root, "missing")));

        await browseAsync(shell, Workspace);

        // The service says that there is no such folder, or the request does not even arrive.
        line.Cuts = _ => !arrives;
        answered.SetResult();
        await opening;

        shell.Problem.Should().BeNull();
        shell.WorkspacePath.Should().Be(Workspace);
        shell.Chat!.Workspace.Should().Be(Workspace);

        // Whatever a request was about, one that does not arrive tells that the connection is lost.
        shell.IsConnected.Should().Be(arrives);

        line.Cuts = _ => false;
        await closeAsync(shell);
    });

    [Fact]
    public Task Open_Should_OpenNothing_WhenThePathThatTheUserWroteLastIsNone() => Ui(async () =>
    {
        LineHandler line = new();

        connector.Connections.Enqueue(() => ConnectionTo(Host, line: line));

        ShellViewModel shell = new(connector, folders, confirmation);

        await shell.ConnectAsync();

        var (browsing, found) = openSlowly(line, () => browseAsync(shell, Workspace));

        await openAsync(shell, "relative");
        found.SetResult();
        await browsing;

        // The user asked for something else since, and corrects that now.
        shell.Problem.Should().Be("'relative' is no full path of a folder.");
        shell.WorkspacePath.Should().Be("relative");
        shell.Chat!.Workspace.Should().BeNull();
        (await Other.GetSessionsAsync(Token)).Should().BeEmpty();

        await closeAsync(shell);
    });

    [Fact]
    public Task Open_Should_KeepThePathThatTheUserWritesMeanwhile() => Ui(async () =>
    {
        LineHandler line = new();
        var second = folder("second");

        connector.Connections.Enqueue(() => ConnectionTo(Host, line: line));

        ShellViewModel shell = new(connector, folders, confirmation);

        await shell.ConnectAsync();

        var (opening, found) = openSlowly(line, () => openAsync(shell, Workspace));

        shell.WorkspacePath = second;
        found.SetResult();
        await opening;

        // The folder is opened, and the path of the next one is not lost with it.
        shell.Chat!.Workspace.Should().Be(Workspace);
        shell.WorkspacePath.Should().Be(second);

        await shell.OpenCommand.ExecuteAsync(null);

        shell.Problem.Should().BeNull();
        shell.Chat.Workspace.Should().Be(second);

        await closeAsync(shell);
    });

    [Fact]
    public Task Open_Should_GoOnWithTheRun_ThatStartsBeforeItsFolderIsFoundAgain() => Ui(async () =>
    {
        LineHandler line = new();

        connector.Connections.Enqueue(() => ConnectionTo(Host, line: line));
        Models.Enqueue(new ScriptedModel(ReadReadme, Answer));
        await AskBeforeReadingAsync();

        ShellViewModel shell = new(connector, folders, confirmation);

        await shell.ConnectAsync();
        await openAsync(shell, Workspace);

        var (opening, found) = openSlowly(line, () => browseAsync(shell, Workspace));

        shell.Chat!.MessageText = task;
        await shell.Chat.SendCommand.ExecuteAsync(null);
        await UntilAsync(() => shell.Chat.Approvals.Count == 1, "the request for approval");
        found.SetResult();
        await opening;

        // The folder is the one that is open already, so there is nothing to open and nothing to say.
        shell.Problem.Should().BeNull();
        shell.Chat.Workspace.Should().Be(Workspace);
        shell.Chat.Approvals.Should().ContainSingle();

        await shell.Chat.Approvals[0].ApproveCommand.ExecuteAsync(null);
        await UntilAsync(() => shell.Chat.Turns is [{ Outcome: not null }], "the end of the run");

        shell.Chat.Turns[0].Outcome!.Summary.Should().Be(Answer);

        await closeAsync(shell);
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Open_Should_LeaveTheSessionsOfOtherClientsAlone_WhoseNumbersWereThoseOfTheServiceBefore(bool late) => Ui(async () =>
    {
        TaskCompletionSource ended = new();
        TaskCompletionSource stopping = new();
        LineHandler line = new();
        var elsewhere = folder("elsewhere");
        var second = folder("second");
        var next = await StartAsync(OptionsOf("next"));
        var other = ClientOf(next, "console");

        connector.Connections.Enqueue(() => ConnectionTo(Host, ended: ended, stopped: stopped, line: line, stopping: stopping));
        connector.Connections.Enqueue(() => ConnectionTo(next));

        ShellViewModel shell = new(connector, folders, confirmation);

        await shell.ConnectAsync();

        var (opening, found) = openSlowly(line, () => openAsync(shell, Workspace));

        if (!late)
        {
            found.SetResult();
            await opening;
        }

        // The numbers of the sessions start again in every service, so the session of the other client has the one of the application before.
        var session = await other.OpenSessionAsync(new(elsewhere), Token);

        ended.SetResult();
        await UntilAsync(() => shell.HasFailed, "the end of the service");

        var connecting = shell.ConnectCommand.ExecuteAsync(null);

        await UntilAsync(() => stopped.Count == 1, "the request to stop the service");

        if (late)
        {
            // The service finds the folder at the last moment, when the application leaves it already.
            found.SetResult();
            await opening;
        }

        (await Other.GetSessionsAsync(Token)).Should().ContainSingle().Which.Id.Should().Be(session.Id);

        stopping.SetResult();
        await connecting;
        await openAsync(shell, second);

        shell.Problem.Should().BeNull();
        shell.Chat!.Workspace.Should().Be(second);
        (await other.GetSessionsAsync(Token)).Select(open => open.Workspace).Should().Equal(elsewhere, second);

        await closeAsync(shell);
    });

    [Fact]
    public Task Open_Should_CloseASessionThatNobodyWaitsForAnyMore_AlsoOneWithTheNumberOfTheServiceBefore() => Ui(async () =>
    {
        TaskCompletionSource ended = new();
        TaskCompletionSource read = new();
        LineHandler line = new() { Holds = LineHandler.To("/v1/settings"), Release = read.Task };
        var next = await StartAsync(OptionsOf("next"));

        connector.Connections.Enqueue(() => ConnectionTo(Host, ended: ended));
        connector.Connections.Enqueue(() => ConnectionTo(next, line: line));

        ShellViewModel shell = new(connector, folders, confirmation);

        await shell.ConnectAsync();
        await openAsync(shell, Workspace);
        ended.SetResult();
        await UntilAsync(() => shell.HasFailed, "the end of the service");

        var connecting = shell.ConnectCommand.ExecuteAsync(null);

        await UntilAsync(() => shell.IsConnected, "the connection to the next service");

        // The first session of the next service is one that the user does not wait for, because there is no such folder as the one chosen last.
        var (opening, found) = openSlowly(line, () => openAsync(shell, folder("second")));

        await browseAsync(shell, Path.Combine(Root, "missing"));
        found.SetResult();
        await opening;
        read.SetResult();
        await connecting;

        shell.Problem.Should().Contain("missing");
        shell.Chat!.Workspace.Should().BeNull();
        (await ClientOf(next, "console").GetSessionsAsync(Token)).Should().BeEmpty();

        await closeAsync(shell);
    });

    [Fact]
    public Task Browse_Should_OpenNothing_WhenTheServiceEndedWhileTheUserLookedForTheFolder() => Ui(async () =>
    {
        TaskCompletionSource ended = new();

        connector.Connections.Enqueue(() => ConnectionTo(Host, ended: ended));

        ShellViewModel shell = new(connector, folders, confirmation);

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
        shell.Chat!.Workspace.Should().BeNull();
        shell.Problem.Should().BeNull();
        (await Other.GetSessionsAsync(Token)).Should().BeEmpty();

        // In a service that ended nothing works any more.
        (await closeAsync(shell)).Should().BeTrue();
    });

    [Theory]
    [InlineData("second", true)]
    [InlineData("workspace", false)]
    public Task Browse_Should_StayInTheFolder_WhenARunStartsThereWhileTheUserLooksForOne(string chosen, bool isAnother) => Ui(async () =>
    {
        var path = folder(chosen);

        connector.Connections.Enqueue(() => ConnectionTo(Host));
        Models.Enqueue(new ScriptedModel(ScriptedModel.Forever));

        ShellViewModel shell = new(connector, folders, confirmation);

        await shell.ConnectAsync();
        await openAsync(shell, Workspace);

        var session = (await Other.GetSessionsAsync(Token)).Single();

        // Another client starts a run in the open folder, and the application learns of it while the dialog is still open.
        folders.WhileOpen = async () =>
        {
            await Other.StartRunAsync(session.Id, TaskRequest.Coding(task), Token);
            await UntilAsync(() => shell.Chat!.IsRunning, "the run of the other client");
        };
        await browseAsync(shell, path);

        // A user who chose another folder does not find it in the window, so he is told why. Whoever chose the open one misses nothing.
        shell.Problem.Should().Be(isAnother ? $"A run works in '{Workspace}' now, so '{path}' was not opened. Open it when the run has ended." : null);
        shell.WorkspacePath.Should().Be(path);
        shell.Chat!.Workspace.Should().Be(Workspace);
        shell.Chat.IsRunning.Should().BeTrue();
        (await Other.GetSessionsAsync(Token)).Should().ContainSingle().Which.Id.Should().Be(session.Id);

        (await closeAsync(shell, true)).Should().BeTrue();
    });

    [Fact]
    public Task Close_Should_AskBeforeTheRunOfTheApplicationIsLost() => Ui(async () =>
    {
        connector.Connections.Enqueue(() => ConnectionTo(Host, stopped: stopped));
        Models.Enqueue(new ScriptedModel(ScriptedModel.Forever));

        ShellViewModel shell = new(connector, folders, confirmation);

        await shell.ConnectAsync();
        await openAsync(shell, Workspace);
        shell.Chat!.MessageText = task;
        await shell.Chat.SendCommand.ExecuteAsync(null);

        // No other folder is opened while a run works.
        commandsOf(shell).Should().Equal(false, false, false, true);

        // A user who says no goes on with the application and the run.
        (await closeAsync(shell, false)).Should().BeFalse();

        confirmation.Questions.Should().Equal(closingQuestion($"run-1 of desktop in {Workspace}"));
        stopped.Should().BeEmpty();
        shell.State.Should().Be(ConnectionState.Connected);
        shell.Chat.IsRunning.Should().BeTrue();

        (await closeAsync(shell, true)).Should().BeTrue();

        confirmation.Questions.Should().HaveCount(2);
        stopped.Should().Equal("stopped");
        shell.State.Should().Be(ConnectionState.Closing);
        commandsOf(shell).Should().Equal(false, false, false, false);
    });

    [Fact]
    public Task Close_Should_AskBeforeTheRunOfAnotherClientIsLost() => Ui(async () =>
    {
        connector.Connections.Enqueue(() => ConnectionTo(Host, stopped: stopped));

        ShellViewModel shell = new(connector, folders, confirmation);

        await shell.ConnectAsync();
        await openAsync(shell, Workspace);

        // The other client works in a session that the application does not show, in the service that the application stops.
        var started = await startAsync(Other, folder("elsewhere"));

        shell.Chat!.IsRunning.Should().BeFalse();

        (await closeAsync(shell, false)).Should().BeFalse();

        confirmation.Questions.Should().Equal(closingQuestion($"run-1 of console in {folder("elsewhere")}"));
        stopped.Should().BeEmpty();
        shell.State.Should().Be(ConnectionState.Connected);
        (await Other.GetSessionAsync(started.Session, Token)).ActiveRun.Should().Be(started.Id);

        // After the run ended nothing is lost any more, so the user is not asked again.
        await Other.StopRunAsync(started.Session, started.Id, Token);
        await EndOfRunAsync(started.Session);

        (await closeAsync(shell)).Should().BeTrue();

        stopped.Should().Equal("stopped");
    });

    [Fact]
    public Task Close_Should_AskAgainAboutARunThatStartedMeanwhile_AndNotAboutOneThatEnded() => Ui(async () =>
    {
        connector.Connections.Enqueue(() => ConnectionTo(Host, stopped: stopped));

        ShellViewModel shell = new(connector, folders, confirmation);

        await shell.ConnectAsync();

        var first = await startAsync(Other, folder("first"));

        // The user takes a while to read a question, and the other client goes on meanwhile.
        confirmation.WhileOpen = async () =>
        {
            await startAsync(Other, folder("second"));

            confirmation.WhileOpen = async () =>
            {
                await Other.StopRunAsync(first.Session, first.Id, Token);
                await EndOfRunAsync(first.Session);
            };
        };

        (await closeAsync(shell, true, true)).Should().BeTrue();

        confirmation.Questions.Should().Equal(
            closingQuestion($"run-1 of console in {folder("first")}"),
            closingQuestionAgain($"run-1 of console in {folder("first")}", $"run-1 of console in {folder("second")}"));
        stopped.Should().Equal("stopped");
    });

    [Fact]
    public Task Close_Should_AskAgainAboutTheRunThatReplacedTheOneOfTheQuestion() => Ui(async () =>
    {
        connector.Connections.Enqueue(() => ConnectionTo(Host, stopped: stopped));

        ShellViewModel shell = new(connector, folders, confirmation);

        await shell.ConnectAsync();

        var first = await startAsync(Other, Workspace);

        // The run of the question ends while the user reads it, and the same client starts another one in the same workspace.
        confirmation.WhileOpen = async () =>
        {
            await Other.StopRunAsync(first.Session, first.Id, Token);
            await EndOfRunAsync(first.Session);
            Models.Enqueue(new ScriptedModel(ScriptedModel.Forever));
            await Other.StartRunAsync(first.Session, TaskRequest.Coding(task), Token);
        };

        // The user agreed to lose the first run. The second one is another decision, and the user says no to it.
        (await closeAsync(shell, true, false)).Should().BeFalse();

        confirmation.Questions.Should().Equal(
            closingQuestion($"run-1 of console in {Workspace}"),
            closingQuestionAgain($"run-2 of console in {Workspace}"));
        stopped.Should().BeEmpty();
        shell.State.Should().Be(ConnectionState.Connected);
        (await Other.GetSessionAsync(first.Session, Token)).ActiveRun.Should().Be("run-2");

        // What the user agreed to before belongs to the request to close that ended with no.
        (await closeAsync(shell, true)).Should().BeTrue();

        confirmation.Questions[^1].Should().Be(closingQuestion($"run-2 of console in {Workspace}"));
        stopped.Should().Equal("stopped");
    });

    [Fact]
    public Task Close_Should_AskAgainAboutTheRunsOfAnotherService_AlthoughTheirNumbersAreTheSame() => Ui(async () =>
    {
        TaskCompletionSource ended = new();
        TaskCompletionSource answered = new();
        LineHandler line = new();
        var next = await StartAsync(OptionsOf("next"));

        connector.Connections.Enqueue(() => ConnectionTo(Host, ended: ended, stopped: stopped, line: line));
        connector.Connections.Enqueue(() => ConnectionTo(next, stopped: stopped));

        ShellViewModel shell = new(connector, folders, confirmation) { Patience = LongestWait };

        await shell.ConnectAsync();

        // Every service counts its sessions and their runs from one.
        var first = await startAsync(Other, Workspace);
        var second = await startAsync(ClientOf(next, "console"), Workspace);

        (second.Session, second.Id).Should().Be((first.Session, first.Id));

        // The application connects again, and its service gives no answer yet.
        await loseAsync(shell, line);
        line.Holds = LineHandler.To("/service");
        line.Cuts = LineHandler.To("/service");
        line.Release = answered.Task;

        var connecting = shell.ConnectCommand.ExecuteAsync(null);

        // While the user reads what is lost in that service, it ends, and the application starts the next one.
        confirmation.WhileOpen = async () =>
        {
            ended.SetResult();
            answered.SetResult();
            await UntilAsync(() => shell.IsConnected, "the connection to the next service");
        };

        (await closeAsync(shell, true, false)).Should().BeFalse();

        confirmation.Questions.Should().Equal(
            closingQuestion($"run-1 of console in {Workspace}"),
            closingQuestionAgain($"run-1 of console in {Workspace}"));

        // Only the service that ended was left.
        stopped.Should().Equal("stopped");
        shell.State.Should().Be(ConnectionState.Connected);

        await connecting;
        (await closeAsync(shell, true)).Should().BeTrue();
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task Close_Should_AskForWhatItCannotName_WhenItsServiceDoesNotAnswer(bool silent) => Ui(async () =>
    {
        LineHandler line = new();

        connector.Connections.Enqueue(() => ConnectionTo(Host, stopped: stopped, line: line));

        ShellViewModel shell = new(connector, folders, confirmation) { Patience = impatient };

        await shell.ConnectAsync();

        // The service takes the request and says nothing, or the request does not arrive.
        line.Holds = _ => silent;
        line.Cuts = _ => true;

        (await closeAsync(shell, false)).Should().BeFalse();

        confirmation.Questions.Should().Equal(closingQuestion(unnamed));
        stopped.Should().BeEmpty();

        (await closeAsync(shell, true)).Should().BeTrue();

        stopped.Should().Equal("stopped");
    });

    [Fact]
    public Task Close_Should_NameTheRuns_WhenItsServiceAnswersAgainWhileTheUserIsAsked() => Ui(async () =>
    {
        LineHandler line = new();

        connector.Connections.Enqueue(() => ConnectionTo(Host, stopped: stopped, line: line));

        ShellViewModel shell = new(connector, folders, confirmation);

        await shell.ConnectAsync();
        await startAsync(Other, Workspace);

        line.Cuts = _ => true;
        confirmation.WhileOpen = () =>
        {
            line.Cuts = _ => false;

            return Task.CompletedTask;
        };

        (await closeAsync(shell, true, false)).Should().BeFalse();

        confirmation.Questions.Should().Equal(closingQuestion(unnamed), closingQuestionAgain($"run-1 of console in {Workspace}"));
        stopped.Should().BeEmpty();

        (await closeAsync(shell, true)).Should().BeTrue();
    });

    [Fact]
    public Task Close_Should_WaitForTheStartOfARunThatIsStillOnItsWay_AndNameTheRun() => Ui(async () =>
    {
        TaskCompletionSource arriving = new();
        LineHandler line = new() { Holds = LineHandler.To("/runs"), Release = arriving.Task };

        connector.Connections.Enqueue(() => ConnectionTo(Host, stopped: stopped, line: line));
        Models.Enqueue(new ScriptedModel(ScriptedModel.Forever));

        ShellViewModel shell = new(connector, folders, confirmation) { Patience = LongestWait };

        await shell.ConnectAsync();
        await openAsync(shell, Workspace);
        shell.Chat!.MessageText = task;
        shell.Chat.SendCommand.Execute(null);

        // The service cannot name a run that it does not know yet.
        (await Other.GetSessionsAsync(Token)).Single().Runs.Should().BeEmpty();

        var closing = closeAsync(shell, true);

        closing.IsCompleted.Should().BeFalse();
        arriving.SetResult();

        (await closing).Should().BeTrue();

        confirmation.Questions.Should().Equal(closingQuestion($"run-1 of desktop in {Workspace}"));
        stopped.Should().Equal("stopped");
    });

    [Fact]
    public Task Close_Should_AskForWhatItCannotName_WhenTheStartOfARunGetsNoAnswer() => Ui(async () =>
    {
        LineHandler line = new() { Holds = LineHandler.To("/runs") };

        connector.Connections.Enqueue(() => ConnectionTo(Host, stopped: stopped, line: line));

        ShellViewModel shell = new(connector, folders, confirmation) { Patience = impatient };

        await shell.ConnectAsync();
        await openAsync(shell, Workspace);
        shell.Chat!.MessageText = task;
        shell.Chat.SendCommand.Execute(null);

        (await closeAsync(shell, true)).Should().BeTrue();

        confirmation.Questions.Should().Equal(closingQuestion(unnamed));
        stopped.Should().Equal("stopped");

        await UntilAsync(() => !shell.Chat.SendCommand.IsRunning, "the end of the request");
    });

    [Fact]
    public Task Close_Should_AskOnceAboutARunWhoseStartWasNotReportedYet() => Ui(async () =>
    {
        LineHandler line = new() { Holds = LineHandler.To("/events") };

        connector.Connections.Enqueue(() => ConnectionTo(Host, stopped: stopped, line: line));
        Models.Enqueue(new ScriptedModel(ScriptedModel.Forever));

        ShellViewModel shell = new(connector, folders, confirmation);

        await shell.ConnectAsync();
        await openAsync(shell, Workspace);
        shell.Chat!.MessageText = task;

        // The run works already, and the event of its start is still on its way.
        await shell.Chat.SendCommand.ExecuteAsync(null);

        shell.Chat.IsRunning.Should().BeTrue();
        shell.Chat.Turns.Should().BeEmpty();

        (await closeAsync(shell, true)).Should().BeTrue();

        confirmation.Questions.Should().Equal(closingQuestion($"run-1 of desktop in {Workspace}"));
        stopped.Should().Equal("stopped");
    });

    [Fact]
    public Task Close_Should_AskNothing_WhenItsServiceEndsWhileTheApplicationLooksWhatWorksThere() => Ui(async () =>
    {
        TaskCompletionSource ended = new();
        TaskCompletionSource answered = new();
        LineHandler line = new();

        connector.Connections.Enqueue(() => ConnectionTo(Host, ended: ended, stopped: stopped, line: line));

        ShellViewModel shell = new(connector, folders, confirmation) { Patience = LongestWait };

        await shell.ConnectAsync();

        line.Holds = LineHandler.To("/sessions");
        line.Cuts = LineHandler.To("/sessions");
        line.Release = answered.Task;

        var closing = closeAsync(shell);

        ended.SetResult();
        answered.SetResult();

        // Nothing works in a service that ended, so it is no matter that it named nothing.
        (await closing).Should().BeTrue();

        confirmation.Questions.Should().BeEmpty();
        shell.State.Should().Be(ConnectionState.Closing);
    });

    [Fact]
    public Task Close_Should_AskNothing_AboutAServiceThatTheApplicationLeavesMeanwhile() => Ui(async () =>
    {
        LineHandler line = new();
        var next = await StartAsync(OptionsOf("next"));

        connector.Connections.Enqueue(() => ConnectionTo(Host, line: line));
        connector.Connections.Enqueue(() => ConnectionTo(next));

        ShellViewModel shell = new(connector, folders, confirmation) { Patience = LongestWait };

        await shell.ConnectAsync();
        await loseAsync(shell, line);

        // The user agreed that the service is stopped for another one. The application looks once more whether the service answers,
        // and at this moment the user closes the application.
        var looks = 0;
        Task<bool>? closing = null;

        line.Holds = LineHandler.To("/sessions");
        line.Cuts = request =>
        {
            if (LineHandler.To("/service")(request) && ++looks == 2)
            {
                closing = shell.CloseAsync();
            }

            return true;
        };
        confirmation.Answers.Enqueue(true);
        await shell.ConnectCommand.ExecuteAsync(null);

        (await closing!).Should().BeTrue();

        confirmation.Questions.Should().Equal(connectingQuestion);
        shell.State.Should().Be(ConnectionState.Closing);
    });

    [Fact]
    public Task Close_Should_HappenOnce_WhateverElseAsksForItMeanwhile() => Ui(async () =>
    {
        TaskCompletionSource stopping = new();

        connector.Connections.Enqueue(() => ConnectionTo(Host, stopped: stopped, stopping: stopping));

        ShellViewModel shell = new(connector, folders, confirmation);

        await shell.ConnectAsync();
        await startAsync(Other, Workspace);

        // The user is asked one question at a time.
        confirmation.WhileOpen = async () => (await shell.CloseAsync()).Should().BeFalse();

        var closing = closeAsync(shell, true);

        await UntilAsync(() => stopped.Count == 1, "the request to stop the service");

        // The service takes a while to stop, and the application leaves it once.
        (await shell.CloseAsync()).Should().BeFalse();
        closing.IsCompleted.Should().BeFalse();

        stopping.SetResult();

        (await closing).Should().BeTrue();

        confirmation.Questions.Should().ContainSingle();
        stopped.Should().Equal("stopped");
    });

    [Fact]
    public Task Close_Should_EndTheRequestsThatStillWaitForAnAnswer() => Ui(async () =>
    {
        LineHandler line = new();

        connector.Connections.Enqueue(() => ConnectionTo(Host, started: false, line: line));

        ShellViewModel shell = new(connector, folders, confirmation);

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

        ShellViewModel shell = new(connector, folders, confirmation);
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
    public Task Close_Should_BeFinal_WhenTheApplicationFindsNoServiceAfterwards() => Ui(async () =>
    {
        TaskCompletionSource searched = new();

        connector.Search = searched.Task;
        connector.Connections.Enqueue(() => throw new AgentServiceException("The agent service 'missing' cannot be started."));

        ShellViewModel shell = new(connector, folders, confirmation);
        var connecting = shell.ConnectAsync();

        (await closeAsync(shell)).Should().BeTrue();

        searched.SetResult();
        await connecting;

        shell.State.Should().Be(ConnectionState.Closing);
        shell.Status.Should().Be("Leaving the agent service...");
        commandsOf(shell).Should().Equal(false, false, false, false);
    });

    [Fact]
    public Task Close_Should_BeFinal_WhenTheServiceBeforeStillStops() => Ui(async () =>
    {
        TaskCompletionSource stopping = new();
        LineHandler line = new();

        // There is one connection only, so the test fails when the application looks for another service.
        connector.Connections.Enqueue(() => ConnectionTo(Host, stopped: stopped, line: line, stopping: stopping));

        ShellViewModel shell = new(connector, folders, confirmation);

        await shell.ConnectAsync();
        await loseAsync(shell, line);

        // The user agreed that the service is stopped for another one, and closes the application before it stopped.
        line.Cuts = _ => true;
        confirmation.Answers.Enqueue(true);

        var connecting = shell.ConnectCommand.ExecuteAsync(null);

        await UntilAsync(() => stopped.Count == 1, "the request to stop the service");

        (await closeAsync(shell)).Should().BeTrue();

        stopping.SetResult();
        await connecting;

        confirmation.Questions.Should().Equal(connectingQuestion);
        shell.State.Should().Be(ConnectionState.Closing);
        stopped.Should().Equal("stopped");
    });

    [Fact]
    public Task Connect_Should_StayWithTheServiceThatStillAnswers_SoThatNoRunIsLost() => Ui(async () =>
    {
        LineHandler line = new();

        connector.Connections.Enqueue(() => ConnectionTo(Host, stopped: stopped, line: line));
        Models.Enqueue(new ScriptedModel(ScriptedModel.Forever));

        ShellViewModel shell = new(connector, folders, confirmation);

        await shell.ConnectAsync();
        await openAsync(shell, Workspace);
        shell.Chat!.MessageText = task;
        await shell.Chat.SendCommand.ExecuteAsync(null);
        await UntilAsync(() => shell.Chat.Turns.Count > 0, "the start of the run");

        var chat = shell.Chat;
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
        shell.Chat.Should().BeSameAs(chat);
        shell.Settings.Should().BeSameAs(settings);
        chat.IsRunning.Should().BeTrue();
        chat.Workspace.Should().Be(Workspace);
        stopped.Should().BeEmpty();

        (await closeAsync(shell, true)).Should().BeTrue();
    });

    [Fact]
    public Task Connect_Should_ShowThePermissionThatTheServiceHas_WhenTheAnswerWasLostWhileARunWorks() => Ui(async () =>
    {
        LineHandler line = new();

        connector.Connections.Enqueue(() => ConnectionTo(Host, stopped: stopped, line: line));
        Models.Enqueue(new ScriptedModel(ScriptedModel.Forever));

        ShellViewModel shell = new(connector, folders, confirmation);

        await shell.ConnectAsync();
        await openAsync(shell, Workspace);
        shell.Chat!.MessageText = task;
        await shell.Chat.SendCommand.ExecuteAsync(null);
        await UntilAsync(() => shell.Chat.Turns.Count > 0, "the start of the run");

        // The user chooses the automatic mode for the next message. The service takes it, and its answer is lost with the connection.
        var settings = shell.Chat.Settings!;

        line.Loses = LineHandler.Changing("/settings");
        settings.Permission = settings.Permissions[1];
        await settings.ChooseCommand.ExecutionTask!;

        shell.HasFailed.Should().BeTrue();
        settings.Problem.Should().StartWith("The agent service cannot be reached. The service may have taken the change all the same.");
        settings.Permission!.Title.Should().Be("Read only");

        // The run goes on, so the folder is not opened again. The window reads all the same what holds in its session.
        line.Loses = _ => false;
        await shell.ConnectCommand.ExecuteAsync(null);

        shell.State.Should().Be(ConnectionState.Connected);
        shell.Chat.IsRunning.Should().BeTrue();
        shell.Chat.Settings.Should().BeSameAs(settings);
        settings.Problem.Should().BeNull();
        settings.Permission.Title.Should().Be("Automatic");

        (await closeAsync(shell, true)).Should().BeTrue();
    });

    [Fact]
    public Task Connect_Should_KeepWhatIsNotSavedInTheSettings_WhenItsServiceStillAnswers() => Ui(async () =>
    {
        LineHandler line = new();

        connector.Connections.Enqueue(() => ConnectionTo(Host, line: line));

        ShellViewModel shell = new(connector, folders, confirmation);

        await shell.ConnectAsync();
        await shell.ToggleSettingsCommand.ExecuteAsync(null);

        var settings = shell.Settings!;

        // The settings get lost on their way to the service, and with them the connection.
        settings.Model = "another";
        line.Cuts = LineHandler.To("/settings");
        await settings.SaveCommand.ExecuteAsync(null);

        shell.HasFailed.Should().BeTrue();
        settings.Problem.Should().Be("The agent service cannot be reached.");

        // The user goes on writing while there is no connection.
        settings.Key = "sk-a-key-that-the-user-entered";
        line.Cuts = _ => false;
        await shell.ConnectCommand.ExecuteAsync(null);

        shell.State.Should().Be(ConnectionState.Connected);
        shell.IsSettingsOpen.Should().BeTrue();
        shell.Settings.Should().BeSameAs(settings);
        settings.Problem.Should().BeNull();
        settings.Notice.Should().Be(notSaved);
        (settings.Model, settings.Key).Should().Be(("another", "sk-a-key-that-the-user-entered"));
        (await serviceOf(Other)).Should().Be(("scripted", false));

        await settings.SaveCommand.ExecuteAsync(null);

        (await serviceOf(Other)).Should().Be(("another", true));

        await closeAsync(shell);
    });

    [Fact]
    public Task Connect_Should_KeepWhatIsNotSavedInTheSettings_ForTheNextService() => Ui(async () =>
    {
        TaskCompletionSource ended = new();
        LineHandler line = new();
        var next = await StartAsync(OptionsOf("next"));
        var other = ClientOf(next, "console");

        connector.Connections.Enqueue(() => ConnectionTo(Host, ended: ended));
        connector.Connections.Enqueue(() => ConnectionTo(next, line: line));

        ShellViewModel shell = new(connector, folders, confirmation);

        await shell.ConnectAsync();
        await shell.ToggleSettingsCommand.ExecuteAsync(null);
        shell.Settings!.Model = "another";
        ended.SetResult();
        await UntilAsync(() => shell.HasFailed, "the end of the service");
        shell.Settings.Key = "sk-a-key-that-the-user-entered";

        // The next service does not answer at first, so the user connects another time.
        line.Cuts = LineHandler.To("/providers");
        await shell.ConnectCommand.ExecuteAsync(null);

        shell.HasFailed.Should().BeTrue();
        shell.IsSettingsOpen.Should().BeTrue();
        (shell.Settings.Model, shell.Settings.Key).Should().Be(("another", "sk-a-key-that-the-user-entered"));

        line.Cuts = _ => false;
        await shell.ConnectCommand.ExecuteAsync(null);

        shell.State.Should().Be(ConnectionState.Connected);
        shell.IsSettingsOpen.Should().BeTrue();
        shell.Settings.Problem.Should().BeNull();
        shell.Settings.Notice.Should().Be(notSaved);
        (shell.Settings.Model, shell.Settings.Key).Should().Be(("another", "sk-a-key-that-the-user-entered"));
        (await serviceOf(other)).Should().Be(("scripted", false));

        // The settings belong to the connection that the application has now.
        await shell.Settings.SaveCommand.ExecuteAsync(null);

        (await serviceOf(other)).Should().Be(("another", true));
        (await serviceOf(Other)).Should().Be(("scripted", false));

        await closeAsync(shell);
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task Connect_Should_ReadTheSettingsAnew_WhenTheUserHadClosedThem(bool answers) => Ui(async () =>
    {
        TaskCompletionSource ended = new();
        LineHandler line = new();
        var next = await StartAsync(OptionsOf("next"));

        connector.Connections.Enqueue(() => ConnectionTo(Host, ended: ended, line: line));
        connector.Connections.Enqueue(() => ConnectionTo(next));

        ShellViewModel shell = new(connector, folders, confirmation);

        await shell.ConnectAsync();
        await shell.ToggleSettingsCommand.ExecuteAsync(null);
        shell.Settings!.Model = "another";
        await shell.ToggleSettingsCommand.ExecuteAsync(null);

        // Only a request gets lost, or the service is gone and another one takes its place.
        if (answers)
        {
            line.Cuts = LineHandler.To("/sessions");
            await openAsync(shell, Workspace);
            line.Cuts = _ => false;
        }
        else
        {
            ended.SetResult();
            await UntilAsync(() => shell.HasFailed, "the end of the service");
        }

        shell.HasFailed.Should().BeTrue();

        await shell.ConnectCommand.ExecuteAsync(null);

        shell.State.Should().Be(ConnectionState.Connected);
        shell.IsSettingsOpen.Should().BeFalse();
        shell.Settings.Model.Should().Be("scripted");
        shell.Settings.Notice.Should().BeNull();

        await closeAsync(shell);
    });

    [Fact]
    public Task Connect_Should_FollowTheSessionAgain_WhenTheServiceStillAnswersAndOnlyTheEventsWereLost() => Ui(async () =>
    {
        LineHandler line = new() { Cuts = LineHandler.To("/events") };

        connector.Connections.Enqueue(() => ConnectionTo(Host, stopped: stopped, line: line));
        Models.Enqueue(new ScriptedModel(ScriptedModel.Forever));

        ShellViewModel shell = new(connector, folders, confirmation);

        await shell.ConnectAsync();
        await openAsync(shell, Workspace);
        await UntilAsync(() => shell.HasFailed, "the loss of the events");

        shell.Chat!.Workspace.Should().BeNull();

        // What another client does in the session meanwhile is shown afterwards.
        var session = (await Other.GetSessionsAsync(Token)).Single();

        await Other.StartRunAsync(session.Id, TaskRequest.Coding(task), Token);
        line.Cuts = _ => false;
        await shell.ConnectCommand.ExecuteAsync(null);

        // The application knows of the run as soon as it is connected, and the events tell afterwards what it did so far.
        shell.Chat.IsRunning.Should().BeTrue();
        shell.Chat.Problem.Should().BeNull();
        await UntilAsync(() => shell.Chat.Turns.Count > 0, "the run of the other client");

        shell.State.Should().Be(ConnectionState.Connected);
        shell.Chat.Workspace.Should().Be(Workspace);
        (await Other.GetSessionsAsync(Token)).Should().ContainSingle().Which.Id.Should().Be(session.Id);
        stopped.Should().BeEmpty();

        // The run is not one of the application, and it works in the session that the application opened.
        (await closeAsync(shell, true)).Should().BeTrue();

        confirmation.Questions.Should().Equal(closingQuestion($"run-1 of console in {Workspace}"));
    });

    [Fact]
    public Task Connect_Should_KeepCommandsDisabled_UntilTheActiveRunIsKnown() => Ui(async () =>
    {
        LineHandler line = new() { Cuts = LineHandler.To("/events") };

        connector.Connections.Enqueue(() => ConnectionTo(Host, line: line));
        Models.Enqueue(new ScriptedModel(ScriptedModel.Forever));

        ShellViewModel shell = new(connector, folders, confirmation);

        await shell.ConnectAsync();
        await openAsync(shell, Workspace);
        await UntilAsync(() => shell.HasFailed, "the loss of the events");

        // Another client starts a run in the folder meanwhile, and its events take their time after the application connected again.
        var session = (await Other.GetSessionsAsync(Token)).Single();

        await Other.StartRunAsync(session.Id, TaskRequest.Coding(task), Token);

        var (_, going) = line.Hold(LineHandler.To("/events"));
        List<bool> canSend = [];

        line.Cuts = _ => false;
        shell.Chat!.MessageText = task;
        shell.Chat.SendCommand.CanExecuteChanged += (_, _) => canSend.Add(shell.Chat.SendCommand.CanExecute(null));
        await shell.ConnectCommand.ExecuteAsync(null);

        shell.Chat.Turns.Should().BeEmpty();
        shell.Chat.IsRunning.Should().BeTrue();
        shell.Chat.StopCommand.CanExecute(null).Should().BeTrue();
        commandsOf(shell).Should().Equal(false, false, false, true);

        going.SetResult();
        await UntilAsync(() => shell.Chat.Turns.Count > 0, "the run of the other client");

        // The service would have refused a message at every moment, and the application offered none.
        canSend.Should().NotBeEmpty().And.NotContain(true);
        commandsOf(shell).Should().Equal(false, false, false, true);

        (await closeAsync(shell, true)).Should().BeTrue();
    });

    [Fact]
    public Task Connect_Should_NotOpenTheFolderBeforeAgain_WhenTheUserOpensAnotherOneMeanwhile() => Ui(async () =>
    {
        TaskCompletionSource ended = new();
        TaskCompletionSource read = new();
        LineHandler line = new() { Holds = LineHandler.To("/v1/settings"), Release = read.Task };
        var second = folder("second");
        var next = await StartAsync(OptionsOf("next"));

        connector.Connections.Enqueue(() => ConnectionTo(Host, ended: ended));
        connector.Connections.Enqueue(() => ConnectionTo(next, line: line));

        ShellViewModel shell = new(connector, folders, confirmation);

        await shell.ConnectAsync();
        await openAsync(shell, Workspace);
        ended.SetResult();
        await UntilAsync(() => shell.HasFailed, "the end of the service");

        // The application still reads the settings of the next service when the user opens a folder there.
        var connecting = shell.ConnectCommand.ExecuteAsync(null);

        await UntilAsync(() => shell.IsConnected, "the connection to the next service");

        var (opening, found) = openSlowly(line, () => openAsync(shell, second));

        read.SetResult();
        await connecting;
        found.SetResult();
        await opening;

        shell.Problem.Should().BeNull();
        shell.WorkspacePath.Should().Be(second);
        shell.Chat!.Workspace.Should().Be(second);
        line.Changes.Should().ContainSingle().Which.Should().StartWith("POST /v1/sessions");

        await closeAsync(shell);
    });

    [Fact]
    public Task Connect_Should_SayNothing_AboutAFolderThatTheServiceBeforeDidNotFindInTime() => Ui(async () =>
    {
        TaskCompletionSource ended = new();
        LineHandler line = new();
        var next = await StartAsync(OptionsOf("next"));

        connector.Connections.Enqueue(() => ConnectionTo(Host, ended: ended, line: line));
        connector.Connections.Enqueue(() => ConnectionTo(next));

        ShellViewModel shell = new(connector, folders, confirmation);

        await shell.ConnectAsync();

        var (opening, _) = openSlowly(line, () => openAsync(shell, Workspace));

        ended.SetResult();
        await UntilAsync(() => shell.HasFailed, "the end of the service");
        await shell.ConnectCommand.ExecuteAsync(null);
        await opening;

        shell.IsConnected.Should().BeTrue();
        shell.Problem.Should().BeNull();
        shell.Chat!.Workspace.Should().BeNull();

        // The path is still in its field, so the user opens the folder in the next service.
        shell.WorkspacePath.Should().Be(Workspace);

        await shell.OpenCommand.ExecuteAsync(null);

        shell.Problem.Should().BeNull();
        shell.Chat.Workspace.Should().Be(Workspace);

        await closeAsync(shell);
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task Connect_Should_AskBeforeItStopsItsServiceThatDoesNotAnswer(bool silent) => Ui(async () =>
    {
        LineHandler line = new();
        var next = await StartAsync(OptionsOf("next"));
        ShellViewModel shell = new(connector, folders, confirmation) { Patience = impatient };
        (ConnectionState, string)? meanwhile = null;

        connector.Connections.Enqueue(() => ConnectionTo(Host, stopped: stopped, line: line));
        connector.Connections.Enqueue(() =>
        {
            meanwhile = (shell.State, shell.Status);

            return ConnectionTo(next, started: false);
        });

        await shell.ConnectAsync();

        var before = shell.Settings!;
        var started = await startAsync(Other, Workspace);

        await loseAsync(shell, line);

        // The service takes the requests and says nothing, or they do not arrive. The run of the other client works on all the same.
        line.Holds = _ => silent;
        line.Cuts = _ => true;
        confirmation.Answers.Enqueue(false);
        await shell.ConnectCommand.ExecuteAsync(null);

        confirmation.Questions.Should().Equal(connectingQuestion);
        stopped.Should().BeEmpty();
        shell.State.Should().Be(ConnectionState.Failed);
        shell.Status.Should().Be("The connection to the agent service is lost. The agent service does not answer.");
        shell.Settings.Should().BeSameAs(before);
        commandsOf(shell).Should().Equal(true, false, false, false);
        (await Other.GetSessionAsync(started.Session, Token)).ActiveRun.Should().Be(started.Id);

        // The user tries it once more, and agrees this time. The application no longer says that the connection is lost then.
        confirmation.Answers.Enqueue(true);
        await shell.ConnectCommand.ExecuteAsync(null);

        confirmation.Questions.Should().Equal(connectingQuestion, connectingQuestion);
        stopped.Should().Equal("stopped");
        meanwhile.Should().Be((ConnectionState.Connecting, "Connecting to the agent service..."));
        shell.State.Should().Be(ConnectionState.Connected);
        shell.Settings.Should().NotBeSameAs(before);

        // What the service before still fails says nothing about the service that the application works with now.
        await before.LoadAsync();

        before.Problem.Should().Be("The client of the agent service was closed before an answer came.");
        shell.State.Should().Be(ConnectionState.Connected);

        (await closeAsync(shell)).Should().BeTrue();
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task Connect_Should_StayWithItsService_WhenItAnswersAgain_WhateverTheUserSaid(bool agreed) => Ui(async () =>
    {
        LineHandler line = new();

        // There is one connection only, so the test fails when the application looks for another service.
        connector.Connections.Enqueue(() => ConnectionTo(Host, stopped: stopped, line: line));

        ShellViewModel shell = new(connector, folders, confirmation);

        await shell.ConnectAsync();

        var before = shell.Settings!;

        await loseAsync(shell, line);

        line.Cuts = _ => true;
        confirmation.WhileOpen = () =>
        {
            line.Cuts = _ => false;

            return Task.CompletedTask;
        };
        confirmation.Answers.Enqueue(agreed);
        await shell.ConnectCommand.ExecuteAsync(null);

        // After a no the application does nothing by itself: the user connects again.
        shell.IsConnected.Should().Be(agreed);

        if (!agreed)
        {
            await shell.ConnectCommand.ExecuteAsync(null);
        }

        shell.State.Should().Be(ConnectionState.Connected);
        shell.Settings.Should().BeSameAs(before);
        confirmation.Questions.Should().Equal(connectingQuestion);
        stopped.Should().BeEmpty();

        (await closeAsync(shell)).Should().BeTrue();
    });

    [Fact]
    public Task Connect_Should_AskNothing_WhenAServiceThatRanAlreadyDoesNotAnswer() => Ui(async () =>
    {
        LineHandler line = new();
        var next = await StartAsync(OptionsOf("next"));

        connector.Connections.Enqueue(() => ConnectionTo(Host, started: false, line: line));
        connector.Connections.Enqueue(() => ConnectionTo(next));

        ShellViewModel shell = new(connector, folders, confirmation);

        await shell.ConnectAsync();
        await loseAsync(shell, line);

        // The application leaves that service running, and what works there goes on.
        line.Cuts = _ => true;
        await shell.ConnectCommand.ExecuteAsync(null);

        confirmation.Questions.Should().BeEmpty();
        shell.State.Should().Be(ConnectionState.Connected);
        shell.Status.Should().Be("Connected to the agent service that the application started.");

        (await closeAsync(shell)).Should().BeTrue();
    });

    [Fact]
    public Task Connect_Should_TurnDownARequestToClose_WhileTheUserIsAsked() => Ui(async () =>
    {
        LineHandler line = new();

        connector.Connections.Enqueue(() => ConnectionTo(Host, stopped: stopped, line: line));

        ShellViewModel shell = new(connector, folders, confirmation);

        await shell.ConnectAsync();
        await loseAsync(shell, line);

        line.Cuts = _ => true;
        confirmation.WhileOpen = async () => (await shell.CloseAsync()).Should().BeFalse();
        confirmation.Answers.Enqueue(false);
        await shell.ConnectCommand.ExecuteAsync(null);

        confirmation.Questions.Should().Equal(connectingQuestion);
        shell.State.Should().Be(ConnectionState.Failed);
        stopped.Should().BeEmpty();

        // After the answer the user can close the application, which asks for the same as a question of its own.
        (await closeAsync(shell, true)).Should().BeTrue();

        confirmation.Questions.Should().Equal(connectingQuestion, closingQuestion(unnamed));
        stopped.Should().Equal("stopped");
    });

    [Fact]
    public Task Connect_Should_AskNothing_WhileTheUserIsAskedAboutClosingTheApplication() => Ui(async () =>
    {
        TaskCompletionSource answered = new();
        LineHandler line = new();

        connector.Connections.Enqueue(() => ConnectionTo(Host, stopped: stopped, line: line));

        ShellViewModel shell = new(connector, folders, confirmation) { Patience = LongestWait };

        await shell.ConnectAsync();
        await startAsync(Other, Workspace);
        await loseAsync(shell, line);

        // The user connects again and closes the application at once, so both look what the service says.
        line.Holds = LineHandler.To("/service");
        line.Cuts = LineHandler.To("/service");
        line.Release = answered.Task;

        var connecting = shell.ConnectCommand.ExecuteAsync(null);

        confirmation.WhileOpen = async () =>
        {
            answered.SetResult();
            await connecting;
        };

        (await closeAsync(shell, false)).Should().BeFalse();

        confirmation.Questions.Should().Equal(closingQuestion($"run-1 of console in {Workspace}"));
        shell.State.Should().Be(ConnectionState.Failed);
        shell.Status.Should().Be("The connection to the agent service is lost. The agent service does not answer.");
        stopped.Should().BeEmpty();

        (await closeAsync(shell, true)).Should().BeTrue();
    });

    [Fact]
    public Task Shell_Should_SayThatTheServiceEnded_AndGoOnWithTheFolderAfterItConnectedAgain() => Ui(async () =>
    {
        TaskCompletionSource ended = new();
        var next = await StartAsync(OptionsOf("next"));

        connector.Connections.Enqueue(() => ConnectionTo(Host, ended: ended, stopped: stopped));
        connector.Connections.Enqueue(() => ConnectionTo(next));

        ShellViewModel shell = new(connector, folders, confirmation);

        await shell.ConnectAsync();
        await openAsync(shell, Workspace);
        shell.Chat!.MessageText = task;

        ended.SetResult();
        await UntilAsync(() => shell.HasFailed, "the end of the service");

        shell.Status.Should().Be("The connection to the agent service is lost. The agent service ended.");
        commandsOf(shell).Should().Equal(true, false, false, false);

        await shell.ConnectCommand.ExecuteAsync(null);

        // The application left the service that ended, and follows the folder in the service that it connected to.
        stopped.Should().Equal("stopped");
        shell.State.Should().Be(ConnectionState.Connected);
        shell.Problem.Should().BeNull();
        shell.Chat.Workspace.Should().Be(Workspace);

        // What the user was writing is still there.
        shell.Chat.MessageText.Should().Be(task);
        (await ClientOf(next, "console").GetSessionsAsync(Token)).Should().ContainSingle().Which.Workspace.Should().Be(Workspace);

        await closeAsync(shell);
    });

    [Fact]
    public Task Shell_Should_NotCountAServiceThatItStoppedItselfAsLost() => Ui(async () =>
    {
        TaskCompletionSource ended = new();

        connector.Connections.Enqueue(() => ConnectionTo(Host, ended: ended));

        ShellViewModel shell = new(connector, folders, confirmation);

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

        ShellViewModel shell = new(connector, folders, confirmation);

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

        ShellViewModel shell = new(connector, folders, confirmation);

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
    public void Shell_Should_NeedAConnectorAFolderPickerAndSomebodyWhoAsksTheUser()
    {
        var withoutConnector = () => new ShellViewModel(null!, folders, confirmation);
        var withoutFolders = () => new ShellViewModel(connector, null!, confirmation);
        var withoutConfirmation = () => new ShellViewModel(connector, folders, null!);

        withoutConnector.Should().Throw<ArgumentNullException>();
        withoutFolders.Should().Throw<ArgumentNullException>();
        withoutConfirmation.Should().Throw<ArgumentNullException>();
    }

    private static string closingQuestion(params string[] lost) =>
        "Closing the application stops its agent service, and what still works there ends as cancelled:\n\n"
        + string.Join('\n', lost.Select(line => "- " + line))
        + "\n\nClose the application?";

    private static string closingQuestionAgain(params string[] lost) =>
        "Closing the application stops its agent service, and what still works there ends as cancelled. The list changed since the last question:\n\n"
        + string.Join('\n', lost.Select(line => "- " + line))
        + "\n\nClose the application?";

    /// <summary>
    /// Closes the application for a user who gives the answers one after the other.
    /// </summary>
    private Task<bool> closeAsync(ShellViewModel shell, params bool[] answers)
    {
        foreach (var answer in answers)
        {
            confirmation.Answers.Enqueue(answer);
        }

        return shell.CloseAsync();
    }

    /// <summary>
    /// Loses one request to the service, so that the application says that the connection is lost, and the user can connect again.
    /// The service and its runs go on.
    /// </summary>
    private static async Task loseAsync(ShellViewModel shell, LineHandler line)
    {
        line.Cuts = LineHandler.To("/settings");
        await shell.ToggleSettingsCommand.ExecuteAsync(null);

        shell.HasFailed.Should().BeTrue();
    }

    /// <summary>
    /// Starts a run that works until it is stopped, in a session of its own.
    /// </summary>
    private async Task<RunInfo> startAsync(AgentServiceClient client, string folder)
    {
        var session = await client.OpenSessionAsync(new(folder), Token);

        Models.Enqueue(new ScriptedModel(ScriptedModel.Forever));

        return await client.StartRunAsync(session.Id, TaskRequest.Coding(task), Token);
    }

    private string folder(string name) => Directory.CreateDirectory(Path.Combine(Root, name)).FullName;

    private static async Task openAsync(ShellViewModel shell, string folder)
    {
        shell.WorkspacePath = folder;
        await shell.OpenCommand.ExecuteAsync(null);
    }

    private Task browseAsync(ShellViewModel shell, string folder)
    {
        folders.Folder = folder;

        return shell.BrowseCommand.ExecuteAsync(null);
    }

    /// <summary>
    /// Opens a folder that the service does not find before the test says so, as one on a drive that is slow to answer.
    /// </summary>
    private static (Task Opening, TaskCompletionSource Found) openSlowly(LineHandler line, Func<Task> open)
    {
        TaskCompletionSource found = new();

        line.Holds = LineHandler.To("/sessions");
        line.Release = found.Task;

        var opening = open();

        line.Holds = _ => false;

        return (opening, found);
    }

    /// <summary>
    /// Lets the service find two folders one after the other: in the order in which the user chose them, or the other way round.
    /// </summary>
    private static async Task arriveAsync(bool inOrder, params (Task Opening, TaskCompletionSource Found)[] chosen)
    {
        foreach (var (opening, found) in inOrder ? chosen : chosen.Reverse())
        {
            found.SetResult();
            await opening;
        }
    }

    /// <returns>The model that the runs of a service call, and whether the service has a key for its provider.</returns>
    private static async Task<(string? Model, bool KeySet)> serviceOf(AgentServiceClient client)
    {
        var service = await client.GetServiceAsync(Token);

        return (service.Model, service.KeySet);
    }

    /// <returns>Whether the user can connect again, choose a folder, open the written folder, and show the settings.</returns>
    private static bool[] commandsOf(ShellViewModel shell) =>
        [shell.ConnectCommand.CanExecute(null), shell.BrowseCommand.CanExecute(null), shell.OpenCommand.CanExecute(null), shell.ToggleSettingsCommand.CanExecute(null)];
}
