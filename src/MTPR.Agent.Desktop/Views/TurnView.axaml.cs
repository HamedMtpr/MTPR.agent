using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using MTPR.Agent.Presentation.Chat;

namespace MTPR.Agent.Desktop.Views;

/// <summary>
/// The view of a message: what the user wrote, the steps of the agent, its answer, and how the run ended.
/// </summary>
public sealed partial class TurnView : UserControl
{
    /// <summary>
    /// Initializes the view.
    /// </summary>
    public TurnView() => InitializeComponent();

    // The user can select the text of one block of the answer. This copies all of it, with the signs that give it its form.
    private async void onCopy(object? sender, RoutedEventArgs e)
    {
        if (DataContext is TurnViewModel { Outcome: { } outcome } && TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard)
        {
            await clipboard.SetTextAsync(outcome.Summary);
        }
    }
}
