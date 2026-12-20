using Avalonia.Controls;
using MTPR.Agent.Presentation;

namespace MTPR.Agent.Desktop.Views;

/// <summary>
/// The window of the application. It shows the shell, and it leaves the agent service before it closes.
/// </summary>
public sealed partial class MainWindow : Window
{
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

        if (shell.CloseQuestion is { } question && !await new ConfirmWindow(question).ShowDialog<bool>(this))
        {
            return;
        }

        await shell.ShutdownAsync();
        left = true;
        Close();
    }
}
