using CommunityToolkit.Mvvm.ComponentModel;

namespace MTPR.Agent.Presentation;

/// <summary>
/// The shell of the application.
/// </summary>
public sealed class ShellViewModel : ObservableObject
{
    /// <summary>
    /// Gets the title of the application.
    /// </summary>
    public string Title { get; } = "MTPR Agent";
}
