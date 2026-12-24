namespace MTPR.Agent.Presentation.Services;

/// <summary>
/// Asks the user before the application does something that cannot be undone. The desktop application shows a window for it.
/// </summary>
public interface IConfirmation
{
    /// <summary>
    /// Asks the user a question that is answered with yes or no.
    /// </summary>
    /// <param name="question">The question.</param>
    /// <returns>Whether the user said yes; a user who gives no answer said no.</returns>
    Task<bool> ConfirmAsync(string question);
}
