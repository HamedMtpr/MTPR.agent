using System.Collections;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using MTPR.Agent.Desktop.Services;
using MTPR.Agent.Desktop.Views;
using MTPR.Agent.Presentation;
using MTPR.Agent.Presentation.Services;

namespace MTPR.Agent.Desktop;

/// <summary>
/// The desktop application: a client of the agent service. It puts the window, the shell and the connector of the service together;
/// what the application shows and does lies in the view models of the presentation.
/// </summary>
public sealed class App : Application
{
    /// <inheritdoc />
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    /// <inheritdoc />
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // The options of the application are the options of the service that it starts.
            var environment = Environment.GetEnvironmentVariables().Cast<DictionaryEntry>().ToDictionary(entry => (string)entry.Key, entry => (string)entry.Value!);
            var service = ServiceConnector.Locate(AppContext.BaseDirectory, environment, desktop.Args ?? []);

            desktop.MainWindow = CreateWindow(new ServiceConnector(service));
        }

        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>
    /// Creates the window of the application, which connects to the agent service when it opens.
    /// </summary>
    /// <param name="connector">Finds the agent service.</param>
    /// <returns>The window.</returns>
    internal static MainWindow CreateWindow(IServiceConnector connector)
    {
        MainWindow window = new();
        ShellViewModel shell = new(connector, new StorageFolderPicker(window), new DialogConfirmation(window));

        window.DataContext = shell;
        window.Opened += async (_, _) => await shell.ConnectAsync();

        return window;
    }
}
