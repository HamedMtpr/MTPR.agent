using Avalonia.Controls;
using MTPR.Agent.Presentation.Chat;

namespace MTPR.Agent.Desktop.Views;

/// <summary>
/// The view of everything that is known about a tool call.
/// </summary>
public sealed partial class ToolCallDetailsView : UserControl
{
    /// <summary>
    /// Initializes the view.
    /// </summary>
    public ToolCallDetailsView() => InitializeComponent();

    /// <summary>
    /// Opens the output when the details have nothing better to show. Whether it stays open is the choice of the user.
    /// </summary>
    /// <param name="e">The change of what the view shows.</param>
    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);

        OutputOpener.IsChecked = DataContext is ToolCallDetails { IsOutputOpen: true };
        ArgumentsOpener.IsChecked = false;
    }
}
