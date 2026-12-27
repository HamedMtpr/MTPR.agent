using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Threading;
using MTPR.Agent.Presentation.Chat;

namespace MTPR.Agent.Desktop.Views;

/// <summary>
/// The view of a message: what the user wrote, the steps of the agent, its answer, and how the run ended.
/// </summary>
public sealed partial class TurnView : UserControl
{
    // So much of the lower edge of the conversation can lie below the button that leads to its end.
    private const double coveredEdge = 48;

    /// <summary>
    /// Initializes the view.
    /// </summary>
    public TurnView() => InitializeComponent();

    /// <summary>
    /// Copies the answer, and says below the button when that failed. Another program can hold the clipboard, and after about a second the
    /// application does not wait for it any longer.
    /// </summary>
    /// <param name="clipboard">The clipboard.</param>
    /// <returns>A task that completes when the answer was copied, or when the view says that it was not.</returns>
    internal async Task CopyAsync(IClipboard clipboard)
    {
        if (DataContext is not TurnViewModel { Outcome: { } outcome })
        {
            return;
        }

        CopyProblem.IsVisible = false;

        try
        {
            await clipboard.SetTextAsync(outcome.Summary);

            // The user can click again while an attempt still waits, and that one may have failed meanwhile.
            CopyProblem.IsVisible = false;
        }
        catch (Exception exception) when (exception is COMException or TimeoutException or UnauthorizedAccessException)
        {
            // These are the errors of a clipboard that the text boxes of Avalonia expect as well.
            CopyProblem.IsVisible = true;

            // The text gets its place with the next layout, and that can be out of sight.
            Dispatcher.UIThread.Post(
                () => CopyProblem.BringIntoView(new Rect(CopyProblem.Bounds.Size).Inflate(new Thickness(0, coveredEdge))),
                DispatcherPriority.Background);
        }
    }

    // The user can select the text of one block of the answer. This copies all of it, with the signs that give it its form.
    private async void onCopy(object? sender, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard)
        {
            await CopyAsync(clipboard);
        }
    }
}
