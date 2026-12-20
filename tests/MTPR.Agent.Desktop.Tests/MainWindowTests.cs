using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using MTPR.Agent.Client;
using MTPR.Agent.Presentation;
using MTPR.Agent.Presentation.Services;

namespace MTPR.Agent.Desktop.Tests;

/// <summary>
/// The window of the application on the headless platform, without an agent service.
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
}
