using Avalonia.Controls;
using Avalonia.Interactivity;

namespace MTPR.Agent.Desktop.Views;

/// <summary>
/// Asks the user a question that is answered with yes or no. A window that is closed without an answer counts as no.
/// </summary>
public sealed partial class ConfirmWindow : Window
{
    /// <summary>
    /// Initializes the window for the designer.
    /// </summary>
    public ConfirmWindow()
        : this(string.Empty)
    {
    }

    /// <summary>
    /// Initializes the window.
    /// </summary>
    /// <param name="question">The question.</param>
    public ConfirmWindow(string question)
    {
        InitializeComponent();
        Question.Text = question;
    }

    private void onYes(object? sender, RoutedEventArgs e) => Close(true);

    private void onNo(object? sender, RoutedEventArgs e) => Close(false);
}
