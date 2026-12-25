using Avalonia.Controls;
using MTPR.Agent.Desktop.Views;
using MTPR.Agent.Presentation.Services;

namespace MTPR.Agent.Desktop.Services;

/// <summary>
/// Asks the user with a window that stands in front of the window of the application until it is answered.
/// </summary>
/// <param name="owner">The window that the question belongs to.</param>
internal sealed class DialogConfirmation(Window owner) : IConfirmation
{
    /// <inheritdoc />
    public Task<bool> ConfirmAsync(string question) => new ConfirmWindow(question).ShowDialog<bool>(owner);
}
