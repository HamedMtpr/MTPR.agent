using Avalonia.Controls;
using Avalonia.Platform.Storage;
using MTPR.Agent.Presentation.Services;

namespace MTPR.Agent.Desktop.Services;

/// <summary>
/// Lets the user choose a folder with the dialog of the system.
/// </summary>
/// <param name="owner">The window that the dialog belongs to.</param>
internal sealed class StorageFolderPicker(TopLevel owner) : IFolderPicker
{
    /// <inheritdoc />
    public async Task<string?> PickAsync(string title)
    {
        var chosen = await owner.StorageProvider.OpenFolderPickerAsync(new() { Title = title, AllowMultiple = false });

        return chosen.Count > 0 ? chosen[0].TryGetLocalPath() : null;
    }
}
