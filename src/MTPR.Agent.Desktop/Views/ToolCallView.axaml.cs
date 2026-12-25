using Avalonia.Controls;

namespace MTPR.Agent.Desktop.Views;

/// <summary>
/// The view of a tool call: what the agent does in a line, and its details below when they are open.
/// </summary>
public sealed partial class ToolCallView : UserControl
{
    /// <summary>
    /// Initializes the view.
    /// </summary>
    public ToolCallView() => InitializeComponent();
}
