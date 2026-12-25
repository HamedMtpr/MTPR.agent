using Avalonia.Controls;

namespace MTPR.Agent.Desktop.Views;

/// <summary>
/// The view of the settings that a session has for itself: how the agent asks for the approval of the user, and what an answer may use.
/// </summary>
public sealed partial class SessionSettingsView : UserControl
{
    /// <summary>
    /// Initializes the view.
    /// </summary>
    public SessionSettingsView() => InitializeComponent();
}
