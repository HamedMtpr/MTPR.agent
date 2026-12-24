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
    /// Holds the window open until the application left the agent service. The shell asks the user first when a run would be lost,
    /// and the window stays open when the user says no. The shell also turns down a second request to close that comes meanwhile.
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

        if (await shell.CloseAsync())
        {
            left = true;
            Close();
        }
    }
}
