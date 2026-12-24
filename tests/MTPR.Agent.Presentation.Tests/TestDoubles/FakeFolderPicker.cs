using MTPR.Agent.Presentation.Services;

namespace MTPR.Agent.Presentation.Tests.TestDoubles;

/// <summary>
/// Chooses the folder that the test names, as a user would in the dialog of the system.
/// </summary>
public sealed class FakeFolderPicker : IFolderPicker
{
    /// <summary>
    /// Gets or sets the folder that the user chooses; <see langword="null"/> for a user who closes the dialog.
    /// </summary>
    public string? Folder { get; set; }

    /// <summary>
    /// Gets or sets what happens while the dialog is open.
    /// </summary>
    public Func<Task> WhileOpen { get; set; } = () => Task.CompletedTask;

    public List<string> Titles { get; } = [];

    public async Task<string?> PickAsync(string title)
    {
        Titles.Add(title);
        await WhileOpen();

        return Folder;
    }
}
