using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using MTPR.Agent.Client;
using MTPR.Agent.Desktop.Views;
using MTPR.Agent.Presentation;
using MTPR.Agent.Presentation.Services;
using MTPR.Agent.ProviderSimulator;
using MTPR.Agent.ProviderSimulator.Models;
using MTPR.Agent.ProviderSimulator.Recordings;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Desktop.Tests;

/// <summary>
/// The application as a user runs it, on the headless platform: it starts the agent service as a process of its own, and the provider
/// simulator of M13 stands in for the provider, so no model is called. The task, its repository and its answers are those of the
/// scenario <c>answer-question</c> of the evaluation.
/// </summary>
public sealed class LiveRunTests : IntegrationTest, IDisposable
{
    private const string task = "What does `ShippingCalculator.Charge` return for a parcel of 3 kilograms to the zone `Remote`? "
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
    public async Task Application_Should_RunATaskThatAResponderAnswers_AndAskTheUserBeforeTheAgentReadsAFile()
    {
        var script = Recording.Load(Path.Combine(repository, "evaluation", "samples", "answer-question.json"));

        await using var simulator = await SimulatorHost.StartAsync(new() { Port = 0, DatabasePath = Database }, Token);
        await using Responder responder = new(simulator, [.. script.Exchanges.Select(exchange => exchange.Answer!)]);

        // The service names no model and no provider, so the user sets both in the application. The agent changes nothing in this run,
        // and it asks before it reads a file.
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

            var settingsView = window.GetVisualDescendants().OfType<SettingsView>().Single();

            settingsView.Find<TextBlock>("SettingsProblem").Text.Should().Contain("The setting 'model' is missing.");
            settingsView.Find<ComboBox>("Provider").SelectedItem.Should().Be(new ProviderInfo("gapgpt", "https://api.gapgpt.app/v1/", NeedsKey: true));
            settingsView.Find<TextBlock>("KeyState").Text.Should().Be("No key is set.");

            settingsView.Find<TextBox>("Address").Text = simulator.UrlOf(ProviderProfile.GapGpt);
            settingsView.Find<TextBox>("Model").Text = "simulated-model";
            settingsView.Find<TextBox>("Key").Text = "sk-a-key-for-the-simulator";
            window.Capture("1-settings");
            window.Click(settingsView.Find<Button>("Test"));
            await Screen.UntilAsync(() => shell.Settings!.Finding is not null || shell.Settings.Problem is not null, "what the test of the connection found");

            settingsView.Find<SelectableTextBlock>("Finding").Text.Should().StartWith("The model 'simulated-model' answered.");
            settingsView.Find<SelectableTextBlock>("Finding").Classes.Should().Contain("good");
            settingsView.Find<TextBlock>("KeyState").Text.Should().Be("A key is set.");
            settingsView.Find<TextBox>("Key").Text.Should().BeNullOrEmpty();
            settingsView.Find<TextBlock>("SettingsProblem").IsVisible.Should().BeFalse();
            window.Capture("2-connection-tested");

            // What the test found is about the model that it asked, so it goes when the user writes another name.
            settingsView.Find<TextBox>("Model").Text = "another-model";
            settingsView.Find<SelectableTextBlock>("Finding").IsVisible.Should().BeFalse();
            settingsView.Find<TextBlock>("Notice").IsVisible.Should().BeFalse();
            settingsView.Find<TextBox>("Model").Text = "simulated-model";

            window.Click(window.Find<Button>("Settings"));

            window.Find<Border>("SettingsPane").IsVisible.Should().BeFalse();

            var runView = window.GetVisualDescendants().OfType<RunView>().Single();

            runView.Find<TextBlock>("Hint").IsVisible.Should().BeTrue();
            runView.Find<Button>("Start").IsEffectivelyEnabled.Should().BeFalse();

            window.Find<TextBox>("WorkspacePath").Text = workspace;
            window.Click(window.Find<Button>("Open"));
            await Screen.UntilAsync(() => shell.Run!.Workspace is not null, "the open folder");

            runView.Find<TextBlock>("Hint").IsVisible.Should().BeFalse();
            runView.Find<TextBox>("TaskText").Text = task;
            window.Click(runView.Find<Button>("Start"));

            // The first answer of the script reads two files, and the agent asks for each of them.
            foreach (var picture in new[] { "3-approval", null })
            {
                await Screen.UntilAsync(() => shell.Run!.Approvals.Count == 1 || shell.Run.Outcome is not null, "a request for approval");

                var asked = shell.Run!.Approvals.Should().ContainSingle().Subject;

                asked.Action.Should().Be("read_file");
                runView.Find<Button>("Stop").IsEffectivelyEnabled.Should().BeTrue();
                runView.Find<Button>("Start").IsEffectivelyEnabled.Should().BeFalse();

                if (picture is not null)
                {
                    window.Capture(picture);
                }

                window.Click(runView.Find<ItemsControl>("Approvals").Buttons("Approve").Single());
                await Screen.UntilAsync(() => !shell.Run.Approvals.Contains(asked) || shell.Run.Problem is not null, "the answer to the request");

                shell.Run.Problem.Should().BeNull();
            }

            await Screen.UntilAsync(() => shell.Run!.Outcome is not null || responder.Failure is not null || responder.Exhausted, "the end of the run");

            responder.Failure.Should().BeNull();
            responder.Exhausted.Should().BeFalse();
            runView.Find<TextBlock>("OutcomeTitle").Text.Should().Be("Succeeded after 3 iterations");
            runView.Find<TextBlock>("OutcomeTitle").Classes.Should().Contain("good");
            runView.Find<SelectableTextBlock>("OutcomeSummary").Text.Should().Contain("17.83");
            runView.Find<TextBlock>("OutcomeCost").Text.Should().Be("Cost: Unknown: the settings give no price for the model");
            runView.Find<TextBlock>("ModelCalls").Text.Should().Be("Model calls 3");
            runView.Find<TextBlock>("ToolCalls").Text.Should().Be("Tool calls 3");
            runView.Find<TextBlock>("Denials").Text.Should().Be("Denied 0");
            runView.Find<ListBox>("Events").ItemCount.Should().Be(shell.Run!.Events.Count).And.BeGreaterThan(8);
            shell.Run.Events.Where(line => line.Kind == "Approval decided").Should().HaveCount(2)
                .And.OnlyContain(line => line.Text.EndsWith("Approved by desktop.", StringComparison.Ordinal));
            runView.Find<Button>("Start").IsEffectivelyEnabled.Should().BeTrue();
            window.Capture("4-outcome");
        });

        // The application stopped its service when its window closed, so nothing holds the data of the service any more.
        window.IsVisible.Should().BeFalse();
    }

    [AvaloniaFact]
    public async Task Application_Should_RunARecordedRun_ThatNeedsNoModel()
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

            // The settings can be used, so the application shows the run and not the settings.
            shell.IsSettingsOpen.Should().BeFalse();
            shell.Settings!.Provider!.Name.Should().Be("local");
            shell.Settings.Address.Should().Be(simulator.UrlOf(ProviderProfile.Local));
            shell.Settings.Model.Should().Be("recorded-model");

            window.Find<TextBox>("WorkspacePath").Text = workspace;
            window.Click(window.Find<Button>("Open"));
            await Screen.UntilAsync(() => shell.Run!.Workspace is not null, "the open folder");

            var runView = window.GetVisualDescendants().OfType<RunView>().Single();

            runView.Find<TextBox>("TaskText").Text = task;
            window.Click(runView.Find<Button>("Start"));
            await Screen.UntilAsync(() => shell.Run!.Outcome is not null, "the end of the run");

            // The reference of the replays names the same end for this recording: succeeded after 3 iterations and 3 calls of the model.
            runView.Find<TextBlock>("OutcomeTitle").Text.Should().Be("Succeeded after 3 iterations");
            runView.Find<SelectableTextBlock>("OutcomeSummary").Text.Should().Contain("17.83");
            runView.Find<TextBlock>("ModelCalls").Text.Should().Be("Model calls 3");
            runView.Find<TextBlock>("Denials").Text.Should().Be("Denied 0");
            shell.Run!.Events.Should().NotContain(line => line.IsProblem);
            window.Capture("5-recorded-run");
        });
    }

    [AvaloniaFact]
    public async Task Application_Should_AskBeforeTheAgentWritesAFile_StopARun_AndAskBeforeClosingEndsOne()
    {
        const string note = "The remote surcharge is 15 %.";
        var written = Path.Combine(workspace, "NOTES.md");

        // The responder answers once, with a file to write, and then nobody answers: the next call of the model waits as long as the test needs.
        var write = "I write the note.\n\n```tool_call\n{ \"name\": \"write_file\", \"arguments\": { \"path\": \"NOTES.md\", \"content\": \"" + note + "\" } }\n```";

        await using var simulator = await SimulatorHost.StartAsync(new() { Port = 0, DatabasePath = Database }, Token);
        await using Responder responder = new(simulator, [SimulatedAnswer.Of(write)]);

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

            window.Find<TextBox>("WorkspacePath").Text = workspace;
            window.Click(window.Find<Button>("Open"));
            await Screen.UntilAsync(() => shell.Run!.Workspace is not null, "the open folder");

            var runView = window.GetVisualDescendants().OfType<RunView>().Single();

            runView.Find<TextBox>("TaskText").Text = "Write a note about the remote surcharge.";
            window.Click(runView.Find<Button>("Start"));
            await Screen.UntilAsync(() => shell.Run!.Approvals.Count == 1 || shell.Run.Outcome is not null, "the request to write a file");

            var asked = shell.Run!.Approvals.Should().ContainSingle().Subject;

            asked.Action.Should().Be("write_file");
            asked.Details.Should().Contain("NOTES.md");
            File.Exists(written).Should().BeFalse();
            window.Capture("6-write-approval");

            window.Click(runView.Find<ItemsControl>("Approvals").Buttons("Approve").Single());
            await Screen.UntilAsync(() => shell.Run.Activity == "Waiting for the model." || shell.Run.Outcome is not null, "the next call of the model");

            // The agent wrote the file once the user approved it, and waits for its model now.
            (await File.ReadAllTextAsync(written, Token)).Should().Be(note);
            runView.Find<TextBlock>("Activity").Text.Should().Be("Waiting for the model.");
            runView.Find<ProgressBar>("Working").IsVisible.Should().BeTrue();

            // The user closes the window, is asked, and says no: the window stays, and the run goes on.
            window.Close();
            await Screen.UntilAsync(() => window.OwnedWindows.OfType<ConfirmWindow>().Any(), "the question before closing");

            var question = window.OwnedWindows.OfType<ConfirmWindow>().Single();

            question.Find<TextBlock>("Question").Text.Should().StartWith("Closing the application stops its agent service")
                .And.Contain($"- the run of desktop in {shell.Run.Workspace}");
            question.Capture("7-closing");
            question.Click(question.Find<Button>("No"));
            await Screen.UntilAsync(() => !window.OwnedWindows.OfType<ConfirmWindow>().Any(), "the answer to the question");

            window.IsVisible.Should().BeTrue();
            shell.Run.IsRunning.Should().BeTrue();

            // The user stops the run, which ends as cancelled at the next step of the agent.
            window.Click(runView.Find<Button>("Stop"));
            await Screen.UntilAsync(() => shell.Run.Outcome is not null, "the end of the run");

            runView.Find<TextBlock>("OutcomeTitle").Text.Should().StartWith("Cancelled after");
            runView.Find<TextBlock>("OutcomeTitle").Classes.Should().NotContain("good");
            runView.Find<ProgressBar>("Working").IsVisible.Should().BeFalse();
            window.Capture("8-stopped");

            // The next run waits for its model as well. The user closes the window and says yes: the application stops its service,
            // which ends the run, and closes.
            window.Click(runView.Find<Button>("Start"));
            await Screen.UntilAsync(() => shell.Run.Activity == "Waiting for the model.", "the call of the model of the next run");

            window.Close();
            await Screen.UntilAsync(() => window.OwnedWindows.OfType<ConfirmWindow>().Any(), "the question before closing");

            question = window.OwnedWindows.OfType<ConfirmWindow>().Single();
            question.Click(question.Find<Button>("Yes"));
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
