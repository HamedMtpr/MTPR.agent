using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;
using MTPR.Agent.Client;
using MTPR.Agent.Desktop.Views;
using MTPR.Agent.Presentation;
using MTPR.Agent.Presentation.Services;
using MTPR.Agent.Presentation.Tests.TestDoubles;
using MTPR.Agent.Service;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Desktop.Tests;

/// <summary>
/// The settings in a window of the headless platform, with a service that runs in the process of the tests. The tests hold a request on its way
/// to the service, and write and click meanwhile as a user does. What the window takes from him then is not lost.
/// </summary>
public sealed class SettingsViewTests : IntegrationTest, IDisposable
{
    private const string first = "http://127.0.0.1:9/gapgpt/v1/";
    private const string address = "http://127.0.0.1:8113/gapgpt/v1/";
    private const string key = "sk-a-key-that-the-user-entered";
    private const string more = "x";
    private const string saved = "The settings are saved. The runs that start from now on use them.";

    // The fields that the user writes into, and everything with which he changes something, in the order in which they stand in the form.
    private static readonly string[] fields = ["Address", "Model", "Key", "KeyVariable", "InputPrice", "OutputPrice"];
    private static readonly string[] controls = ["Provider", .. fields, "Save", "Test", "RemoveKey"];

    private readonly string root = Path.Combine(Path.GetTempPath(), "mtpr-desktop-" + Guid.NewGuid().ToString("N"));
    private readonly LineHandler line = new();

    public SettingsViewTests()
    {
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, "agent.json"), """{ "model": "scripted" }""");
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        line.Dispose();
        TestDirectory.Delete(root);
    }

    [AvaloniaTheory]
    [InlineData("Save", "/provider")]
    [InlineData("Save", "/settings")]
    [InlineData("Save", "/service")]
    [InlineData("Test", "/provider")]
    [InlineData("Test", "/service")]
    public Task Form_Should_TakeNothingFromTheUser_WhileTheSettingsAreSaved(string asked, string held) =>
        inFormAsync(async (window, view, _, other) =>
        {
            fillIn(view);

            await lockedAsync(window, view, held, () => click(window, view.Find<Button>(asked)));

            // What stood in the form at the click is what the service has now, and the form shows it.
            textsOf(view).Should().Equal(address, "another", string.Empty, string.Empty, "0.14", "0.55");

            var service = await other.GetServiceAsync(Token);

            (service.Address, service.Model, service.KeySet).Should().Be((address, "another", true));
        });

    [AvaloniaFact]
    public Task Form_Should_TakeNothingFromTheUser_WhileTheKeyIsRemoved() =>
        inFormAsync(async (window, view, _, other) =>
        {
            await other.ChangeKeyAsync("gapgpt", new(Key: "sk-the-key-before"), Token);
            fillIn(view);

            await lockedAsync(window, view, "/key", () => click(window, view.Find<Button>("RemoveKey")));

            // What the user wrote before is not saved with it, and stays. That holds for the key as well that he entered for the place of the other one.
            textsOf(view).Should().Equal(address, "another", key, string.Empty, "0.14", "0.55");
            (await other.GetServiceAsync(Token)).KeySet.Should().BeFalse();
        });

    [AvaloniaTheory]
    [InlineData("/service")]
    [InlineData("/settings")]
    public Task Form_Should_TakeNothingFromTheUser_WhileTheSettingsAreRead(string held) =>
        inFormAsync(async (window, view, settings, _) =>
        {
            await lockedAsync(window, view, held, () => settings.LoadAsync());

            textsOf(view).Should().Equal(first, "scripted", string.Empty, string.Empty, string.Empty, string.Empty);
        });

    [AvaloniaFact]
    public Task Form_Should_TakeWhatTheUserWrites_WhileTheModelTakesItsTimeToAnswerATest() =>
        inFormAsync(async (window, view, _, other) =>
        {
            var (leaving, going) = line.Hold(LineHandler.To("/check"));
            var test = click(window, view.Find<Button>("Test"));

            await leaving.WaitAsync(Screen.LongestWait, Token);

            // The user goes on, and saves what he wrote, while the model still thinks about its answer.
            window.TryWrite(view.Find<TextBox>("Model"), more).Should().BeTrue();
            await click(window, view.Find<Button>("Save")).WaitAsync(Screen.LongestWait, Token);

            view.Find<TextBlock>("Notice").Text.Should().Be(saved);
            window.TryWrite(view.Find<TextBox>("KeyVariable"), more).Should().BeTrue();

            going.SetResult();
            await test.WaitAsync(Screen.LongestWait, Token);

            view.Find<TextBlock>("Notice").Text.Should().Be("The settings were changed while the test ran, so what it found does not count for them.");
            view.Find<SelectableTextBlock>("Finding").IsVisible.Should().BeFalse();
            view.Find<TextBox>("KeyVariable").Text.Should().Be(more);
            (await other.GetServiceAsync(Token)).Model.Should().Be(view.Find<TextBox>("Model").Text).And.Contain(more);
        });

    [AvaloniaFact]
    public Task Form_Should_SayWhatIsSaved_WhenTheServiceTakesOnlyAPart() =>
        inFormAsync(async (window, view, _, other) =>
        {
            var file = Path.Combine(root, "agent.json");

            fillIn(view);

            // Somebody writes a setting into the configuration file that the agent refuses, so the service takes no other setting of the runs.
            await File.WriteAllTextAsync(file, """{ "model": "scripted", "maxIterations": -1 }""", Token);
            await click(window, view.Find<Button>("Save")).WaitAsync(Screen.LongestWait, Token);

            view.Find<TextBlock>("Problem").IsEffectivelyVisible.Should().BeTrue();
            view.Find<TextBlock>("Problem").Text.Should().Contain("maxIterations");
            view.Find<TextBlock>("Notice").IsEffectivelyVisible.Should().BeTrue();
            view.Find<TextBlock>("Notice").Text.Should().Be(
                "The service saved the provider, its address and its key. It did not save the model and its prices. Correct the problem and save again.");
            textsOf(view).Should().Equal(address, "another", string.Empty, string.Empty, "0.14", "0.55");
            window.Capture("settings-partly-saved");

            await File.WriteAllTextAsync(file, """{ "model": "scripted" }""", Token);
            await click(window, view.Find<Button>("Save")).WaitAsync(Screen.LongestWait, Token);

            view.Find<TextBlock>("Problem").IsEffectivelyVisible.Should().BeFalse();
            view.Find<TextBlock>("Notice").Text.Should().Be(saved);
            (await other.GetServiceAsync(Token)).Model.Should().Be("another");
        });

    [AvaloniaFact]
    public Task Window_Should_KeepTheSettingsOpen_UntilTheServiceTookOrRefusedThem() =>
        inApplicationAsync(async (window, _) =>
        {
            var view = window.All<SettingsView>().Single();

            view.Find<TextBox>("Address").Text = "no address";

            var (leaving, going) = line.Hold(LineHandler.To("/provider"));
            var saving = click(window, view.Find<Button>("Save"));

            await leaving.WaitAsync(Screen.LongestWait, Token);

            window.Find<Button>("Settings").IsEffectivelyEnabled.Should().BeFalse();

            going.SetResult();
            await saving.WaitAsync(Screen.LongestWait, Token);

            // The user reads why nothing was saved, and what he wrote is still there to be corrected.
            view.Find<TextBlock>("Problem").IsEffectivelyVisible.Should().BeTrue();
            view.Find<TextBlock>("Problem").Text.Should().Be("The address 'no address' is no address of a service on HTTP or HTTPS.");
            view.Find<TextBox>("Address").Text.Should().Be("no address");
            window.Find<Button>("Settings").IsEffectivelyEnabled.Should().BeTrue();
        });

    [AvaloniaFact]
    public Task Window_Should_KeepWhatIsNotSaved_WhenItConnectsToTheNextService() =>
        inApplicationAsync(async (window, next) =>
        {
            window.All<SettingsView>().Single().Find<TextBox>("Model").Text = "another";
            next.Ended.SetResult();
            await Screen.UntilAsync(() => window.Find<Button>("Connect").IsEffectivelyEnabled, "the loss of the connection");

            // The user goes on writing while there is no connection.
            window.All<SettingsView>().Single().Find<TextBox>("Key").Text = key;

            await click(window, window.Find<Button>("Connect")).WaitAsync(Screen.LongestWait, Token);

            var view = window.All<SettingsView>().Single();

            textsOf(view).Should().Equal(first, "another", key, string.Empty, string.Empty, string.Empty);
            view.Find<ComboBox>("Provider").SelectedItem.Should().BeOfType<ProviderInfo>().Which.Name.Should().Be("gapgpt");
            view.Find<TextBlock>("Notice").Text.Should().Be("What you changed here is kept until you save it or close the settings.");
            window.Capture("settings-kept");

            await click(window, view.Find<Button>("Save")).WaitAsync(Screen.LongestWait, Token);

            view.Find<TextBlock>("Notice").Text.Should().Be(saved);

            using var other = clientOf(next.Service);
            var service = await other.GetServiceAsync(Token);

            (service.Model, service.KeySet).Should().Be(("another", true));
        });

    /// <summary>
    /// Lets the user write and click everywhere while a request is on its way, and says that the form takes nothing from him until its answer
    /// is there, and everything afterwards.
    /// </summary>
    private async Task lockedAsync(Window window, SettingsView view, string held, Func<Task> ask)
    {
        var (leaving, going) = line.Hold(LineHandler.To(held));
        var request = ask();

        await leaving.WaitAsync(Screen.LongestWait, Token);

        var before = textsOf(view);

        fields.Where(field => window.TryWrite(view.Find<TextBox>(field), more)).Should().BeEmpty("the answer replaces what a field takes now");
        controls.Where(control => view.Find<Control>(control).IsEffectivelyEnabled).Should().BeEmpty();
        textsOf(view).Should().Equal(before);
        window.Capture("settings-locked");

        going.SetResult();
        await request.WaitAsync(Screen.LongestWait, Token);

        controls.Where(control => !view.Find<Control>(control).IsEffectivelyEnabled).Should().BeEmpty();
    }

    /// <summary>
    /// Changes the settings in the form as a user does who sets up another server.
    /// </summary>
    private static void fillIn(SettingsView view)
    {
        view.Find<TextBox>("Address").Text = address;
        view.Find<TextBox>("Model").Text = "another";
        view.Find<TextBox>("Key").Text = key;
        view.Find<TextBox>("InputPrice").Text = "0.14";
        view.Find<TextBox>("OutputPrice").Text = "0.55";
    }

    private static List<string?> textsOf(SettingsView view) => [.. fields.Select(field => view.Find<TextBox>(field).Text)];

    /// <summary>
    /// Clicks a button.
    /// </summary>
    /// <returns>What the click started.</returns>
    private static Task click(Window window, Button button)
    {
        window.Click(button);

        return ((IAsyncRelayCommand)button.Command!).ExecutionTask!;
    }

    /// <summary>
    /// Shows the form of the settings alone in a window, after the settings were read.
    /// </summary>
    private async Task inFormAsync(Func<Window, SettingsView, SettingsViewModel, AgentServiceClient, Task> test)
    {
        await using var service = await startAsync("data");
        using var client = clientOf(service, line);
        using var other = clientOf(service);
        SettingsViewModel settings = new(client, new(), _ => { }, () => Task.CompletedTask);
        SettingsView view = new() { DataContext = settings };
        Window window = new() { Width = 400, Height = 1_000, Content = view };

        await window.ShowAsync("settings", async () =>
        {
            await settings.LoadAsync();
            await test(window, view, settings, other);
        });
    }

    /// <summary>
    /// Shows the window of the application with open settings. It is connected to a service, and finds the next one when that one ended.
    /// </summary>
    private async Task inApplicationAsync(Func<Window, (TaskCompletionSource Ended, ServiceHost Service), Task> test)
    {
        await using var service = await startAsync("data");
        await using var next = await startAsync("next");
        TaskCompletionSource ended = new();
        FakeConnector connector = new();

        connector.Connections.Enqueue(() => new(clientOf(service, line), started: false, ended.Task, () => ValueTask.CompletedTask));
        connector.Connections.Enqueue(() => new(clientOf(next), started: false, new TaskCompletionSource().Task, () => ValueTask.CompletedTask));

        var window = App.CreateWindow(connector);

        await window.ShowAsync("application", async () =>
        {
            await Screen.UntilAsync(() => window.Find<Button>("Settings").IsEffectivelyEnabled, "the connection to the service");
            await click(window, window.Find<Button>("Settings")).WaitAsync(Screen.LongestWait, Token);
            await test(window, (ended, next));
        });
    }

    private Task<ServiceHost> startAsync(string data) =>
        ServiceHost.StartAsync(
            new()
            {
                SettingsFiles = [Path.Combine(root, "agent.json")],
                DataDirectory = Path.Combine(root, data),
                Address = new(first),
                Models = () => new ScriptedModel("ok"),
            },
            Token);

    private static AgentServiceClient clientOf(ServiceHost service, LineHandler? line = null) =>
        new(service.Handshake, line is null ? "console" : "desktop", line) { ReconnectAttempts = 1, ReconnectDelay = TimeSpan.FromMilliseconds(10) };
}
