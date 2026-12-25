using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;

namespace MTPR.Agent.Desktop.Views;

/// <summary>
/// The view of the settings: the provider, its address, its key, the model and its price, and the test of the connection. What came of a
/// button stands below the buttons, and the view brings it into sight.
/// </summary>
public sealed partial class SettingsView : UserControl
{
    // What is brought into sight does not stand at the very edge of the window.
    private const double space = 16;

    /// <summary>
    /// Initializes the view.
    /// </summary>
    public SettingsView()
    {
        InitializeComponent();
        show(Problem);
        show(Notice);
        show(Finding);
    }

    // The settings are longer than a small window, so what appears at their end would be out of sight.
    private static void show(Control result) =>
        result.PropertyChanged += (_, change) =>
        {
            if (change.Property == IsVisibleProperty && result.IsVisible)
            {
                // It gets its place with the next layout.
                Dispatcher.UIThread.Post(
                    () => result.BringIntoView(new Rect(result.Bounds.Size).Inflate(new Thickness(0, space))),
                    DispatcherPriority.Background);
            }
        };
}
