using Avalonia.Controls;
using MTPR.Agent.Presentation;

namespace MTPR.Agent.Desktop.Views;

/// <summary>
/// The window of the application. It shows the shell, and it leaves the agent service before it closes.
/// </summary>
public sealed partial class MainWindow : Window
{
    private bool leaving;
    private bool left;

    /// <summary>
    /// Initializes the window.
    /// </summary>
    public MainWindow() => InitializeComponent();

    /// <summary>
    /// Holds the window open until the application left the agent service, and asks the user first when a run would be lost.
    /// </summary>
    /// <param name="e">The request to close the window.</param>
    protected override async void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);

        if (left || DataContext is not ShellViewModel shell)
        {
            return;
        }

        e.Cancel = true;

        // A second request to close changes nothing while the application leaves the service.
        if (leaving || (shell.CloseQuestion is { } question && !await new ConfirmWindow(question).ShowDialog<bool>(this)))
        {
            return;
        }

        leaving = true;
        await shell.ShutdownAsync();
        left = true;
        Close();
    }
}
