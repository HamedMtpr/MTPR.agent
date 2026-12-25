using CommunityToolkit.Mvvm.ComponentModel;
using MTPR.Agent.Client;
using MTPR.Agent.Presentation.Formatting;

namespace MTPR.Agent.Presentation.Chat;

/// <summary>
/// The change of a file: what happened to it, and the lines that are new, gone, or around them. The user can close the lines of a file.
/// </summary>
public sealed class ChangeViewModel : ObservableObject
{
    private readonly IReadOnlyList<DifferenceLine> lines;
    private bool isExpanded;

    /// <summary>
    /// Initializes the change.
    /// </summary>
    /// <param name="change">The change, as the service reported it.</param>
    /// <param name="isExpanded">Whether its lines are shown at first.</param>
    internal ChangeViewModel(ChangeInfo change, bool isExpanded)
    {
        this.isExpanded = isExpanded;
        lines = string.IsNullOrEmpty(change.Difference) ? [] : DifferenceText.Parse(change.Difference);
        Verb = Wording.Words(change.Type);
        Path = change.OldPath is null ? change.Path : $"{change.OldPath} \u2192 {change.Path}";
        Size = ToolCallNote.SizeOf(change.AddedLines, change.DeletedLines);
        Remark = (change.Difference, change.Type) switch
        {
            (null, _) => "The difference of this file cannot be shown.",
            ({ Length: > 0 }, _) => string.Empty,
            (_, "added" or "deleted") => "The file is empty.",
            _ => "The content of the file stays the same.",
        };
    }

    /// <summary>
    /// Gets what happened to the file, such as <c>Modified</c>.
    /// </summary>
    public string Verb { get; }

    /// <summary>
    /// Gets the file, and where it was before when it moved.
    /// </summary>
    public string Path { get; }

    /// <summary>
    /// Gets how many lines are new and how many are gone.
    /// </summary>
    public string Size { get; }

    /// <summary>
    /// Gets why there are no lines to show; empty when there are.
    /// </summary>
    public string Remark { get; }

    /// <summary>
    /// Gets or sets a value indicating whether the lines are shown.
    /// </summary>
    public bool IsExpanded
    {
        get => isExpanded;
        set
        {
            SetProperty(ref isExpanded, value);
            OnPropertyChanged(nameof(Lines));
        }
    }

    /// <summary>
    /// Gets the lines of the change; empty while they are not shown, so that a change of many files does not fill the screen at once.
    /// </summary>
    public IReadOnlyList<DifferenceLine> Lines => isExpanded ? lines : [];

    /// <summary>
    /// Describes the changes of several files.
    /// </summary>
    /// <param name="changes">The changes.</param>
    /// <param name="mostExpanded">The number of files up to which the lines of all of them are shown at first; of more, only the names are.</param>
    /// <returns>The changes.</returns>
    internal static IReadOnlyList<ChangeViewModel> Of(IReadOnlyList<ChangeInfo> changes, int mostExpanded) =>
        [.. changes.Select(change => new ChangeViewModel(change, changes.Count <= mostExpanded))];
}
