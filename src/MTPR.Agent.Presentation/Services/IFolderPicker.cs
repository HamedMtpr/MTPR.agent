namespace MTPR.Agent.Presentation.Services;

/// <summary>
/// Lets the user choose a folder. The desktop application shows the dialog of the system for it.
/// </summary>
public interface IFolderPicker
{
    /// <summary>
    /// Asks the user for a folder.
    /// </summary>
    /// <param name="title">What the folder is chosen for.</param>
    /// <returns>The full path of the folder, or <see langword="null"/> when the user chose none.</returns>
    Task<string?> PickAsync(string title);
}
