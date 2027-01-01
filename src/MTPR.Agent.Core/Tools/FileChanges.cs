using System.Diagnostics.CodeAnalysis;
using MTPR.Agent.Core.Analyzers;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Repositories;

namespace MTPR.Agent.Core.Tools;

/// <summary>
/// Describes the changes that the file tools make, so that the user sees them before approving a call, and whoever shows the run after it.
/// </summary>
internal static class FileChanges
{
    // Nobody reads a larger difference, and the comparison would only take time.
    private const int maxCharacters = 1_000_000;
    private const long maxBytes = 4 * 1024 * 1024;

    public static FileChange Added(string path, string after) => describe(path, FileChangeType.Added, string.Empty, after);

    /// <param name="path">The path as the call names it.</param>
    /// <param name="before">The text before the change, or <see langword="null"/> when it cannot be shown.</param>
    /// <param name="after">The text after the change.</param>
    public static FileChange Modified(string path, string? before, string after) => describe(path, FileChangeType.Modified, before, after);

    /// <param name="path">The path as the call names it.</param>
    /// <param name="before">The text of the file, or <see langword="null"/> when it cannot be shown.</param>
    public static FileChange Deleted(string path, string? before) => describe(path, FileChangeType.Deleted, before, string.Empty);

    public static FileChange Moved(string source, string destination) =>
        new(normalize(destination), FileChangeType.Renamed, 0, 0, string.Empty) { OldPath = normalize(source) };

    /// <summary>
    /// Describes a change of which only the path is known, because it was found by comparing the workspace after it happened.
    /// </summary>
    public static FileChange Found(string path, FileChangeType type) => new(path, type, 0, 0, null);

    /// <returns>A file whose text is described, or <see langword="null"/> when the file is too large for that or no UTF-8 text.</returns>
    public static async Task<Utf8TextFile?> ReadAsync(string path, CancellationToken cancellationToken) =>
        new FileInfo(path).Length > maxBytes ? null : await Utf8TextFile.ReadAsync(path, cancellationToken);

    /// <summary>
    /// Reports that a file is no longer what the user approved the change of, so that the call leaves it as it is.
    /// </summary>
    public static ToolResult Outdated(ToolCall call, string path) => new(
        call.Id,
        ToolStatus.Failed,
        $"'{path}' changed while the call waited for approval, so the call changed nothing."
        + " Read the file again and repeat the change with its present content.");

    /// <summary>
    /// Reports that a file contains already what the call asks for, so that there is nothing to approve, to write and to show.
    /// </summary>
    /// <param name="call">The call to answer.</param>
    /// <param name="path">The path as the call names it.</param>
    /// <param name="note">What the model has to know besides, or an empty text.</param>
    public static ToolResult Unchanged(ToolCall call, string path, string note = "") => new(
        call.Id,
        ToolStatus.Succeeded,
        $"'{path}' has this content already, so the call changed nothing.{note}");

    /// <summary>
    /// Reports that a call names a directory, before the user is asked for something that the call cannot do.
    /// </summary>
    /// <param name="call">The call to answer.</param>
    /// <param name="path">The path as the call names it.</param>
    /// <param name="action">What the tool does with a file, such as <c>deleted</c>.</param>
    public static ToolResult RefusedDirectory(ToolCall call, string path, string action) => new(
        call.Id,
        ToolStatus.Failed,
        $"'{path}' is a directory. Only files can be {action}.");

    private static FileChange describe(string path, FileChangeType type, string? before, string? after)
    {
        if (!canBeShown(before) || !canBeShown(after))
        {
            return new(normalize(path), type, 0, 0, null);
        }

        var difference = TextDifference.Between(before, after);

        return new(normalize(path), type, difference.AddedLines, difference.DeletedLines, difference.Text);
    }

    // A null character marks a binary file, also when its bytes happen to be valid UTF-8.
    private static bool canBeShown([NotNullWhen(true)] string? text) =>
        text is { Length: <= maxCharacters } && !text.Contains('\0', StringComparison.Ordinal);

    // A model writes the same path in several ways. One form lets the changes of a file be found together.
    private static string normalize(string path)
    {
        var portable = path.Replace('\\', '/');

        return portable.StartsWith("./", StringComparison.Ordinal) ? portable[2..] : portable;
    }
}
