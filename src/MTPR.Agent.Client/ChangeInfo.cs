using System.Text.Json.Serialization;

namespace MTPR.Agent.Client;

/// <summary>
/// The change of one file, in a form that a person can read: before the user approves it, and after a tool made it.
/// </summary>
/// <param name="Path">The path of the file as the tool call names it, with <c>/</c> between its parts.</param>
/// <param name="Type"><c>added</c>, <c>modified</c>, <c>deleted</c>, <c>renamed</c> or <c>copied</c>.</param>
/// <param name="AddedLines">The number of lines added.</param>
/// <param name="DeletedLines">The number of lines deleted.</param>
/// <param name="Difference">
/// The hunks of the unified difference between the file before and after the change, in which a line that starts with <c>\</c> is a remark.
/// It is empty when the content stays the same, as for a file that moves, and <see langword="null"/> when it cannot be shown:
/// the file is no UTF-8 text or too large, or only its path is known.
/// </param>
public sealed record ChangeInfo(string Path, string Type, int AddedLines, int DeletedLines, string? Difference)
{
    /// <summary>
    /// Gets the path of the file before it moved; <see langword="null"/> for a file that stays where it is.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? OldPath { get; init; }
}
