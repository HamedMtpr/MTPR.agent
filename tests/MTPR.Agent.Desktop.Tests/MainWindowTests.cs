using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using MTPR.Agent.Client;
using MTPR.Agent.Presentation;
using MTPR.Agent.Presentation.Services;

namespace MTPR.Agent.Desktop.Tests;

/// <summary>
/// The window of the application on the headless platform, without an agent service that answers.
/// </summary>
public sealed class MainWindowTests
{
    [AvaloniaFact]
    public async Task Window_Should_SayWhyItHasNoService_AndOfferToConnectAgain()
    {
        NoService connector = new();
        var window = App.CreateWindow(connector);
        var shell = (ShellViewModel)window.DataContext!;

        await window.ShowAsync("no-service", async () =>
        {
            await Screen.UntilAsync(() => shell.HasFailed, "a connection that failed");

            window.Title.Should().Be("MTPR Agent");
            window.Find<TextBlock>("Status").Text.Should().Be("No agent service runs, and none can be started on this machine.");
            window.Find<TextBlock>("Status").Classes.Should().Contain("problem");
            window.Find<Button>("Connect").IsVisible.Should().BeTrue();
            window.Find<ProgressBar>("Connecting").IsVisible.Should().BeFalse();

            // Without a service nothing can be opened, and there are no settings to show.
            window.Find<Button>("Open").IsEffectivelyEnabled.Should().BeFalse();
            window.Find<Button>("Browse").IsEffectivelyEnabled.Should().BeFalse();
            window.Find<Button>("Settings").IsEffectivelyEnabled.Should().BeFalse();
            window.Find<Border>("SettingsPane").IsVisible.Should().BeFalse();
            window.Capture("no-service");

            // The user asks to connect again, which fails as before.
            window.Click(window.Find<Button>("Connect"));
            await Screen.UntilAsync(() => connector.Attempts == 2 && shell.HasFailed, "the second attempt");
        });

        window.IsVisible.Should().BeFalse();
    }

    [AvaloniaFact]
    public async Task Window_Should_AskTheUserOnce_BeforeItStopsAServiceThatDoesNotAnswer()
    {
        SilentService connector = new();
        var window = App.CreateWindow(connector);
        var shell = (ShellViewModel)window.DataContext!;

        await window.ShowAsync("silent-service", async () =>
        {
            await Screen.UntilAsync(() => shell.HasFailed, "a service that does not answer");

            window.Click(window.Find<Button>("Connect"));

            var question = await window.QuestionAsync("the question before connecting again");

            question.Find<TextBlock>("Question").Text.Should().StartWith("Connecting the application again stops its agent service");
            question.Capture("silent-service");

            // The window is asked to close while the question is open. It opens no second question, and it stays.
            window.Close();

            (await window.QuestionAsync("the one question")).Should().BeSameAs(question);
            window.IsVisible.Should().BeTrue();

            await question.AnswerAsync("No");
            await Screen.UntilAsync(() => window.Find<Button>("Connect").IsEffectivelyEnabled, "the offer to connect again");

            // The user said no, so the service goes on, and what works in it as well.
            window.Find<TextBlock>("Status").Text.Should().Be("The connection to the agent service is lost. The agent service does not answer.");
            connector.Stops.Should().Be(0);
            connector.Attempts.Should().Be(1);

            window.Click(window.Find<Button>("Connect"));
            question = await window.QuestionAsync("the question of the second attempt");
            await question.AnswerAsync("Yes");
            await Screen.UntilAsync(() => connector.Attempts == 2 && shell.HasFailed, "the search for another service");

            connector.Stops.Should().Be(1);
            window.Find<TextBlock>("Status").Text.Should().Be("No other agent service can be started on this machine.");
        });

        // Without a service the application has nothing to ask about when it closes.
        window.IsVisible.Should().BeFalse();
    }

    /// <summary>
    /// A machine on which no agent service runs and none can be started.
    /// </summary>
    private sealed class NoService : IServiceConnector
    {
        public int Attempts { get; private set; }

        public Task<ServiceConnection> ConnectAsync(CancellationToken cancellationToken)
        {
            Attempts++;

            throw new AgentServiceException("No agent service runs, and none can be started on this machine.");
        }
    }

    /// <summary>
    /// A machine on which the application starts a service that never answers, and no other one after it.
    /// </summary>
    private sealed class SilentService : IServiceConnector
    {
        public int Attempts { get; private set; }

        public int Stops { get; private set; }

        public Task<ServiceConnection> ConnectAsync(CancellationToken cancellationToken)
        {
            Attempts++;

            if (Attempts > 1)
            {
                throw new AgentServiceException("No other agent service can be started on this machine.");
            }

            AgentServiceClient client = new(new(ServiceProtocol.Version, new("http://127.0.0.1:9/"), "a-secret"), "desktop", new Unreachable());

            return Task.FromResult<ServiceConnection>(new(client, started: true, ended: new TaskCompletionSource().Task, stop: () =>
            {
                Stops++;

                return ValueTask.CompletedTask;
            }));
        }
    }

    /// <summary>
    /// Fails every request as a network does that cannot reach the service.
    /// </summary>
    private sealed class Unreachable : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            throw new HttpRequestException("No connection could be made.");
    }
}
