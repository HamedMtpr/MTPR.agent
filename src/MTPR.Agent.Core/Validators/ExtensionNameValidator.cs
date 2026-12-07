using System.Text.RegularExpressions;

namespace MTPR.Agent.Core.Validators;

/// <summary>
/// Checks extension identifiers and the names of extension tools.
/// A tool name starts with the identifier of its extension, so two extensions cannot claim the same name
/// and no extension can take the name of a built-in tool.
/// </summary>
public static partial class ExtensionNameValidator
{
    /// <summary>
    /// The text between the extension identifier and the rest of a tool name. Built-in tool names never contain it.
    /// </summary>
    public const string ToolNamespaceSeparator = "__";

    /// <summary>
    /// The largest number of characters of an extension identifier.
    /// </summary>
    public const int MaxIdLength = 32;

    /// <summary>
    /// The largest number of characters of a tool name, including the extension identifier.
    /// </summary>
    public const int MaxToolNameLength = 64;

    /// <summary>
    /// Determines whether a text is a valid extension identifier: lower-case words of letters and digits
    /// that are separated by single underscores and start with a letter.
    /// </summary>
    /// <param name="id">The identifier to check.</param>
    /// <returns><see langword="true"/> when the identifier is valid.</returns>
    public static bool IsValidId(string? id) =>
        id is not null && id.Length <= MaxIdLength && wordsPattern().IsMatch(id);

    /// <summary>
    /// Determines whether a tool name belongs to the namespace of an extension:
    /// the extension identifier, <see cref="ToolNamespaceSeparator"/>, and lower-case words separated by single underscores.
    /// </summary>
    /// <param name="extensionId">Identifier of the extension that contributes the tool.</param>
    /// <param name="name">The tool name to check.</param>
    /// <returns><see langword="true"/> when the name is valid for the extension.</returns>
    public static bool IsValidToolName(string extensionId, string? name)
    {
        ArgumentNullException.ThrowIfNull(extensionId);

        var prefix = extensionId + ToolNamespaceSeparator;

        return name is not null
            && name.Length <= MaxToolNameLength
            && name.StartsWith(prefix, StringComparison.Ordinal)
            && wordsPattern().IsMatch(name[prefix.Length..]);
    }

    [GeneratedRegex(@"^[a-z][a-z0-9]*(?:_[a-z0-9]+)*\z", RegexOptions.CultureInvariant)]
    private static partial Regex wordsPattern();
}
