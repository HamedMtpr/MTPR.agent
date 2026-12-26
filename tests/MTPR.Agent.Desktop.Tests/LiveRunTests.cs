using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using MTPR.Agent.Client;
using MTPR.Agent.Desktop.Views;
using MTPR.Agent.Presentation;
using MTPR.Agent.Presentation.Chat;
using MTPR.Agent.Presentation.Services;
using MTPR.Agent.ProviderSimulator;
using MTPR.Agent.ProviderSimulator.Models;
using MTPR.Agent.ProviderSimulator.Recordings;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Desktop.Tests;

/// <summary>
/// The application as a user runs it, on the headless platform: it starts the agent service as a process of its own, and the provider
/// simulator of M13 stands in for the provider, so no model is called. The first question, its repository and its answers are those of the
/// scenario <c>answer-question</c> of the evaluation.
/// </summary>
public sealed class LiveRunTests : IntegrationTest, IDisposable
{
    private const string question = "What does `ShippingCalculator.Charge` return for a parcel of 3 kilograms to the zone `Remote`? "
        + "Give the amount and say how it comes about. Do not change any file.";

    private static readonly string repository = repositoryRoot();
    private static readonly string service = Path.Combine(AppContext.BaseDirectory, "MTPR.Agent.Service.dll");

    private readonly string root = Path.Combine(Path.GetTempPath(), "mtpr-desktop-" + Guid.NewGuid().ToString("N"));
    private readonly string workspace;

    public LiveRunTests()
    {
        workspace = Path.Combine(root, "workspace");
        copy(Path.Combine(repository, "evaluation", "scenarios", "answer-question", "workspace"), workspace);
        Directory.CreateDirectory(Path.Combine(root, "simulator"));
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private string Database => Path.Combine(root, "simulator", "simulator.db");

    public void Dispose() => TestDirectory.Delete(root);

    [AvaloniaFact]
    public async Task Application_Should_AnswerTwoMessagesOfOneConversation_AndAskTheUserBeforeTheAgentReadsAFile()
    {
        var script = Recording.Load(Path.Combine(repository, "evaluation", "samples", "answer-question.json"));
        var further = SimulatedAnswer.Of("The same parcel to the zone `National` costs **10.75**: 7.25 for the first kilogram, and 2 x 1.75 for the others.");

        await using var simulator = await SimulatorHost.StartAsync(new() { Port = 0, DatabasePath = Database }, Token);
        await using Responder responder = new(simulator, [.. script.Exchanges.Select(exchange => exchange.Answer!), further]);

        // The service names no model and no provider, so the user sets both in the application, and with them what the model costs. The agent
        // changes nothing in this session, and it asks before it reads a file.
        var settings = Path.Combine(root, "agent.json");

        await File.WriteAllTextAsync(
            settings,
            """{ "maxIterations": 10, "permissions": { "mode": "readOnly", "rules": [{ "tool": "read_file", "decision": "ask" }] } }""",
            Token);

        var window = App.CreateWindow(connectorOf("--settings", settings));
        var shell = (ShellViewModel)window.DataContext!;

        await window.ShowAsync("responder", async () =>
        {
            await Screen.UntilAsync(() => shell.IsSettingsOpen, "the settings of a service that names no model");

            window.Find<TextBlock>("Status").Text.Should().Be("Connected to the agent service that the application started.");

            var settingsView = window.All<SettingsView>().Single();

            settingsView.Find<TextBlock>("SettingsProblem").Text.Should().Contain("The setting 'model' is missing.");
            settingsView.Find<ComboBox>("Provider").SelectedItem.Should().Be(new ProviderInfo("gapgpt", "https://api.gapgpt.app/v1/", NeedsKey: true));
            settingsView.Find<TextBlock>("KeyState").Text.Should().Be("No key is set.");

            settingsView.Find<TextBox>("Address").Text = simulator.UrlOf(ProviderProfile.GapGpt);
            settingsView.Find<TextBox>("Model").Text = "simulated-model";
            settingsView.Find<TextBox>("Key").Text = "sk-a-key-for-the-simulator";
            settingsView.Find<TextBox>("InputPrice").Text = "0.15";
            settingsView.Find<TextBox>("OutputPrice").Text = "0.6";
            window.Capture("1-settings");
            window.Click(settingsView.Find<Button>("Test"));
            await Screen.UntilAsync(() => shell.Settings!.Finding is not null || shell.Settings.Problem is not null, "what the test of the connection found");

            var finding = settingsView.Find<SelectableTextBlock>("Finding");

            finding.Text.Should().StartWith("The model 'simulated-model' answered.");
            finding.Classes.Should().Contain("good");

            // The settings are longer than the window, and what the test found stands at their end. The user does not have to look for it.
            window.AreaOf(settingsView).Contains(window.AreaOf(finding)).Should().BeTrue();
            settingsView.Find<TextBlock>("KeyState").Text.Should().Be("A key is set.");
            settingsView.Find<TextBox>("Key").Text.Should().BeNullOrEmpty();
            settingsView.Find<TextBlock>("SettingsProblem").IsVisible.Should().BeFalse();
            window.Capture("2-connection-tested");

            // What the test found is about the model that it asked, so it goes when the user writes another name.
            settingsView.Find<TextBox>("Model").Text = "another-model";
            finding.IsVisible.Should().BeFalse();
            settingsView.Find<TextBlock>("Notice").IsVisible.Should().BeFalse();
            settingsView.Find<TextBox>("Model").Text = "simulated-model";

            window.Click(window.Find<Button>("Settings"));

            window.Find<Border>("SettingsPane").IsVisible.Should().BeFalse();

            var view = window.All<ChatView>().Single();
            var chat = shell.Chat!;

            view.Find<TextBlock>("Hint").Text.Should().StartWith("Open the folder of a repository");
            view.Find<TextBox>("Message").Text = question;
            view.Find<Button>("Send").IsEffectivelyEnabled.Should().BeFalse();

            await openAsync(window);

            view.Find<TextBlock>("Hint").Text.Should().StartWith("Ask the agent something about the code");
            window.Click(view.Find<Button>("Send"));

            // The first answer of the script reads two files, and the agent asks for each of them.
            string[] files = ["src/Shipping/ShippingCalculator.cs", "src/Shipping/ZoneFees.cs"];

            foreach (var file in files)
            {
                await Screen.UntilAsync(() => chat.Approvals.Count == 1 || !chat.IsRunning, "a request for approval");

                var request = view.All<ApprovalView>().Should().ContainSingle().Subject;

                request.Find<TextBlock>("Title").Text.Should().Be("The agent asks for your approval: Read file");
                request.Find<SelectableTextBlock>("Details").Text.Should().Contain(file);
                view.Find<TextBlock>("Activity").Text.Should().Be("Waiting for your approval.");
                view.Find<Button>("Stop").IsEffectivelyEnabled.Should().BeTrue();
                view.Find<Button>("Send").IsEffectivelyEnabled.Should().BeFalse();
                window.Capture("3-approval-" + Path.GetFileNameWithoutExtension(file));
                await approveAsync(window);
            }

            await endOfAnswerAsync(chat, responder);

            var first = view.All<TurnView>().Should().ContainSingle().Subject;

            first.Find<SelectableTextBlock>("Message").Text.Should().Be(question);
            first.Find<FormattedTextView>("Answer").TextOf().Should().StartWith("ShippingCalculator.Charge(3m, Zone.Remote) returns 17.83.");
            first.Find<TextBlock>("OutcomeTitle").Text.Should().Be("Succeeded after 3 iterations");
            first.Find<TextBlock>("OutcomeTitle").Classes.Should().Contain("good");
            first.Find<TextBlock>("OutcomeChanges").Text.Should().Be("No file changed");
            first.Find<TextBlock>("OutcomeCost").Text.Should().MatchRegex(@"^Cost: 0\.\d{1,4} USD$");
            first.All<ToolCallView>().Select(call => (call.Find<TextBlock>("Title").Text, call.Find<TextBlock>("Subject").Text, call.Find<TextBlock>("Approval").Text))
                .Should().StartWith([
                    ("Read file", "src/Shipping/ShippingCalculator.cs", "Approved by you"),
                    ("Read file", "src/Shipping/ZoneFees.cs", "Approved by you"),
                ]);
            (chat.ModelCalls, chat.ToolCalls, chat.Denials).Should().Be((3, 3, 0));

            // The user writes on, and the agent knows what the message is about: the request to the model holds the conversation before it.
            var message = view.Find<TextBox>("Message");

            message.Text.Should().BeNullOrEmpty();
            message.Focus();
            message.Text = "And to the zone `National`?";
            window.Press(PhysicalKey.Enter);
            await Screen.UntilAsync(() => chat.Turns.Count == 2, "the second message");
            await endOfAnswerAsync(chat, responder);

            var turns = view.All<TurnView>();

            turns.Should().HaveCount(2);
            turns[1].Find<TextBlock>("Divider").IsEffectivelyVisible.Should().BeFalse();
            turns[1].Find<FormattedTextView>("Answer").TextOf().Should().StartWith("The same parcel to the zone National costs 10.75");
            turns[1].Find<TextBlock>("OutcomeTitle").Text.Should().Be("Succeeded after 1 iteration");
            turns[0].All<ToolCallView>().Should().BeEmpty();
            view.Find<TextBlock>("Total").Text.Should().MatchRegex(@"^2 messages, 0\.\d{1,4} USD$");
            window.Capture("4-conversation");

            var asked = await lastRequestAsync(simulator);

            asked.Select(sent => sent.Text).Should()
                .Contain(sent => sent.Contains(question, StringComparison.Ordinal))
                .And.Contain(sent => sent.Contains("returns **17.83**", StringComparison.Ordinal))
                .And.Contain(sent => sent.Contains("And to the zone `National`?", StringComparison.Ordinal));
        });

        // The application stopped its service when its window closed, so nothing holds the data of the service any more.
        window.IsVisible.Should().BeFalse();
    }

    [AvaloniaFact]
    public async Task Application_Should_ShowARecordedRun_ThatNeedsNoModel()
    {
        // A run of the first validation round of M14, as a model answered it then. The simulator gives the recorded answers in their order.
        var recording = Recording.Load(Path.Combine(repository, "evaluation", "validation", "blind-1", "recordings", "answer-question.json"));

        await using var simulator = await SimulatorHost.StartAsync(new() { Port = 0, DatabasePath = Database, Replay = recording }, Token);

        var settings = Path.Combine(root, "agent.json");

        await File.WriteAllTextAsync(
            settings,
            $$"""{ "model": "recorded-model", "toolCalls": "{{recording.ToolCalls}}", "maxIterations": 40, "permissions": { "mode": "readOnly", "rules": [] } }""",
            Token);

        // The options of the application are the options of its service: here they name the simulator as a local server, which needs no key.
        var window = App.CreateWindow(connectorOf("--settings", settings, "--provider", "local", "--address", simulator.UrlOf(ProviderProfile.Local)));
        var shell = (ShellViewModel)window.DataContext!;

        await window.ShowAsync("recorded-run", async () =>
        {
            await Screen.UntilAsync(() => shell.IsConnected && shell.Settings!.Model.Length > 0, "the settings of the service");

            // The settings can be used, so the application shows the chat and not the settings.
            shell.IsSettingsOpen.Should().BeFalse();
            shell.Settings!.Provider!.Name.Should().Be("local");
            shell.Settings.Address.Should().Be(simulator.UrlOf(ProviderProfile.Local));
            shell.Settings.Model.Should().Be("recorded-model");

            await openAsync(window);

            var view = window.All<ChatView>().Single();
            var chat = shell.Chat!;

            view.Find<TextBox>("Message").Text = question;
            window.Click(view.Find<Button>("Send"));
            await Screen.UntilAsync(() => chat.Turns is [{ Outcome: not null }], "the end of the run");

            // The reference of the replays names the same end for this recording: succeeded after 3 iterations and 3 calls of the model.
            var turn = view.All<TurnView>().Single();

            turn.Find<TextBlock>("OutcomeTitle").Text.Should().Be("Succeeded after 3 iterations");
            turn.Find<FormattedTextView>("Answer").TextOf().Should().Contain("17.83");
            (chat.ModelCalls, chat.ToolCalls, chat.Denials).Should().Be((3, 7, 0));

            // The run was recorded with the tools for the knowledge of a workspace, which the sessions of the application do not have. The
            // chat says at the one call for such a tool that it failed, and nothing else in it is a problem.
            var calls = turn.All<ToolCallView>();

            calls.Should().HaveCount(7);
            calls.Where(call => call.DataContext is ToolCallViewModel { HasFailed: true }).Select(call => call.Find<TextBlock>("Title").Text).Should().Equal("Find symbols");
            window.Capture("5-recorded-run");
        });
    }

    [AvaloniaFact]
    public async Task Application_Should_ShowTheChangeBeforeTheAgentWritesIt_StopARun_WriteWithoutAskingInTheAutomaticMode_AndAskBeforeClosingEndsARun()
    {
        const string note = "The remote surcharge is 15 %.";
        const string longerNote = note + " It is added to the whole charge.";
        var written = Path.Combine(workspace, "NOTES.md");

        // Each of the two runs writes a file and asks its model again. That answer takes as long as the test needs.
        var slow = SimulatedAnswer.Of("The note is written.") with { DelayMilliseconds = (int)TimeSpan.FromMinutes(10).TotalMilliseconds };
        var script = Recording.OfAnswers(writing(note), slow, writing(longerNote), slow);

        await using var simulator = await SimulatorHost.StartAsync(new() { Port = 0, DatabasePath = Database, Replay = script }, Token);

        // Without a word about permissions the agent asks before it changes a file or runs a command.
        var settings = Path.Combine(root, "agent.json");

        await File.WriteAllTextAsync(settings, """{ "model": "simulated-model" }""", Token);

        var window = App.CreateWindow(connectorOf("--settings", settings, "--provider", "local", "--address", simulator.UrlOf(ProviderProfile.Local)));
        var shell = (ShellViewModel)window.DataContext!;
        TaskCompletionSource closed = new();

        window.Closed += (_, _) => closed.TrySetResult();

        await window.ShowAsync("write-approval", async () =>
        {
            await Screen.UntilAsync(() => shell.IsConnected && shell.Settings!.Model.Length > 0, "the settings of the service");
            await openAsync(window);

            var view = window.All<ChatView>().Single();
            var chat = shell.Chat!;
            var permission = view.Find<ComboBox>("Permission");

            permission.TextOf().Should().Be("Approval: Manual");

            view.Find<TextBox>("Message").Text = "Write a note about the remote surcharge.";
            window.Click(view.Find<Button>("Send"));
            await Screen.UntilAsync(() => chat.Approvals.Count == 1 || !chat.IsRunning, "the request to write a file");

            // The user sees what the file will hold, and nothing is written yet.
            var request = view.All<ApprovalView>().Should().ContainSingle().Subject;

            request.Find<TextBlock>("Title").Text.Should().Be("The agent asks for your approval: Write file");
            request.Find<SelectableTextBlock>("Details").Text.Should().Contain("NOTES.md");
            request.All<ChangeView>().Should().ContainSingle().Which.TextOf().Should().Contain("NOTES.md").And.Contain(note);
            File.Exists(written).Should().BeFalse();
            window.Capture("6-write-approval");

            await approveAsync(window);
            await secondCallOfTheModelAsync(chat);

            // The agent wrote the file once the user approved it, and waits for its model now.
            (await File.ReadAllTextAsync(written, Token)).Should().Be(note);
            view.Find<TextBlock>("Activity").Text.Should().Be("Waiting for the model.");
            view.Find<ProgressBar>("Working").IsEffectivelyVisible.Should().BeTrue();

            // The user closes the window, is asked, and says no: the window stays, and the run goes on.
            window.Close();

            var closing = await window.QuestionAsync("the question before closing");

            closing.Find<TextBlock>("Question").Text.Should().StartWith("Closing the application stops its agent service")
                .And.Contain($"- run-1 of desktop in {chat.Workspace}");
            closing.Capture("7-closing");
            await closing.AnswerAsync("No");

            window.IsVisible.Should().BeTrue();
            chat.IsRunning.Should().BeTrue();

            // The user stops the run, which ends as cancelled at the next step of the agent.
            window.Click(view.Find<Button>("Stop"));
            await Screen.UntilAsync(() => !chat.IsRunning, "the end of the run");

            var stopped = view.All<TurnView>().Single();

            stopped.Find<TextBlock>("OutcomeTitle").Text.Should().StartWith("Cancelled after");
            stopped.Find<TextBlock>("OutcomeTitle").Classes.Should().NotContain("good");
            stopped.Find<TextBlock>("OutcomeChanges").Text.Should().Be("1 file changed");
            view.Find<ProgressBar>("Working").IsEffectivelyVisible.Should().BeFalse();
            window.Capture("8-stopped");

            // The user does not want to be asked about each file, says so for this session, and sends the next message at once. The message
            // waits until the service has the choice, so its run writes the file without a question, and then waits for its model as well.
            permission.Focus();
            window.Press(PhysicalKey.ArrowDown);
            view.Find<TextBox>("Message").Text = "Say that it is added to the whole charge.";
            window.Click(view.Find<Button>("Send"));
            await Screen.UntilAsync(() => chat.Turns.Count == 2 || !chat.IsRunning, "the second message");

            chat.Problem.Should().BeNull();
            chat.Settings!.Problem.Should().BeNull();
            permission.TextOf().Should().Be("Approval: Automatic");

            await secondCallOfTheModelAsync(chat);

            (await File.ReadAllTextAsync(written, Token)).Should().Be(longerNote);

            var call = view.All<TurnView>()[^1].All<ToolCallView>().Should().ContainSingle().Subject;

            call.Find<TextBlock>("Title").Text.Should().Be("Write file");
            call.Find<TextBlock>("Approval").IsEffectivelyVisible.Should().BeFalse();
            call.All<DifferenceView>().Should().ContainSingle().Which.TextOf().Should().Contain(longerNote);
            window.Capture("9-automatic");

            // The user closes the window and says yes: the application stops its service, which ends the run, and closes.
            window.Close();
            closing = await window.QuestionAsync("the question before closing");

            closing.Find<TextBlock>("Question").Text.Should().Contain($"- run-2 of desktop in {chat.Workspace}");
            await closing.AnswerAsync("Yes");
            await closed.Task.WaitAsync(TimeSpan.FromMinutes(2), Token);
        });

        window.IsVisible.Should().BeFalse();
    }

    /// <summary>
    /// Creates the connector of an application that works with a service of its own alone, which keeps its data in the directory of the test.
    /// The options are those of the application, which gives them to the service that it starts.
    /// </summary>
    private ServiceConnector connectorOf(params string[] options) =>
        new(ServiceConnector.Locate(
            AppContext.BaseDirectory,
            new Dictionary<string, string> { [ServiceConnector.ProgramVariable] = service },
            ["--data", Path.Combine(root, "data"), "--endpoint-file", "none", .. options]));

    private static SimulatedAnswer writing(string note) =>
        SimulatedAnswer.Of(
            "I write the note.\n\n```tool_call\n{ \"name\": \"write_file\", \"arguments\": { \"path\": \"NOTES.md\", \"content\": \"" + note + "\" } }\n```");

    // Opens the folder of the repository, as the user does who writes its path.
    private async Task openAsync(Window window)
    {
        var shell = (ShellViewModel)window.DataContext!;

        window.Find<TextBox>("WorkspacePath").Text = workspace;
        window.Click(window.Find<Button>("Open"));
        await Screen.UntilAsync(() => shell.Chat!.Settings is { Summary.Length: > 0 } || shell.Problem is not null, "the open folder");

        shell.Problem.Should().BeNull();
    }

    private static async Task approveAsync(Window window)
    {
        var chat = ((ShellViewModel)window.DataContext!).Chat!;
        var asked = chat.Approvals.Single();

        window.Click(window.All<ApprovalView>().Single().Find<Button>("Approve"));
        await Screen.UntilAsync(() => !chat.Approvals.Contains(asked) || chat.Problem is not null, "the answer to the request");

        chat.Problem.Should().BeNull();
    }

    // The second iteration begins when the tool of the first one did its work. The activity alone does not tell that: it stays the same for the
    // moment between the answer of the model and the start of the tool.
    private static Task secondCallOfTheModelAsync(ChatViewModel chat) =>
        Screen.UntilAsync(() => chat is { Iteration: 2, Activity: "Waiting for the model." } || !chat.IsRunning, "the second call of the model");

    private static async Task endOfAnswerAsync(ChatViewModel chat, Responder responder)
    {
        await Screen.UntilAsync(() => chat.Turns[^1].Outcome is not null || responder.Failure is not null || responder.Exhausted, "the end of the run");

        responder.Failure.Should().BeNull();
        responder.Exhausted.Should().BeFalse();
    }

    // The conversation that the model got with its last request.
    private static async Task<IReadOnlyList<ConversationMessage>> lastRequestAsync(SimulatorHost simulator)
    {
        using var client = simulator.CreateClient();
        var exchanges = await client.ExchangesAsync((await client.StatusAsync(Token)).Run, Token);

        return (await client.ExchangeAsync(exchanges[^1].Id, Token)).Messages!;
    }

    private static string repositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (!File.Exists(Path.Combine(directory!.FullName, "MTPR.Agent.slnx")))
        {
            directory = directory.Parent;
        }

        return directory.FullName;
    }

    // The repository of a scenario, without what a build left in it.
    private static void copy(string source, string target)
    {
        Directory.CreateDirectory(target);

        foreach (var file in Directory.EnumerateFiles(source))
        {
            File.Copy(file, Path.Combine(target, Path.GetFileName(file)));
        }

        foreach (var directory in Directory.EnumerateDirectories(source).Where(directory => Path.GetFileName(directory) is not ("bin" or "obj")))
        {
            copy(directory, Path.Combine(target, Path.GetFileName(directory)));
        }
    }

    /// <summary>
    /// Answers the requests that wait in the simulator, as a person or a program does that stands in for the model: the test of the connection
    /// with the word that it asks for, and the requests of the run with the answers of the script in their order.
    /// </summary>
    private sealed class Responder : IAsyncDisposable
    {
        private readonly CancellationTokenSource stopping = new();
        private readonly Task answering;

        public Responder(SimulatorHost simulator, IReadOnlyList<SimulatedAnswer> answers)
        {
            answering = Task.Run(() => answerAsync(simulator, answers));
        }

        /// <summary>
        /// Gets what went wrong while the responder answered; <see langword="null"/> when nothing did.
        /// </summary>
        public Exception? Failure { get; private set; }

        /// <summary>
        /// Gets a value indicating whether a request came after the last answer of the script. Nobody answers it.
        /// </summary>
        public bool Exhausted { get; private set; }

        public async ValueTask DisposeAsync()
        {
            await stopping.CancelAsync();
            await answering;
            stopping.Dispose();
        }

        private async Task answerAsync(SimulatorHost simulator, IReadOnlyList<SimulatedAnswer> answers)
        {
            using var client = simulator.CreateClient();
            var next = 0;

            try
            {
                while (true)
                {
                    if (await client.NextAsync(TimeSpan.FromSeconds(30), stopping.Token) is not { } waiting)
                    {
                        continue;
                    }

                    if (waiting.Messages is [{ Text: "Reply with the word ok." }])
                    {
                        await client.AnswerAsync(waiting.Id, SimulatedAnswer.Of("ok"), stopping.Token);
                    }
                    else if (next < answers.Count)
                    {
                        await client.AnswerAsync(waiting.Id, answers[next++], stopping.Token);
                    }
                    else
                    {
                        Exhausted = true;

                        return;
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // The test is over.
            }
            catch (Exception exception)
            {
                Failure = exception;
            }
        }
    }
}
