using System.Text.RegularExpressions;

namespace MTPR.Agent.Core.Validators;

/// <summary>
/// Checks the identifier of an engineering task. The identifier names the checkpoint file of the task,
/// so it consists of letters, digits, hyphens and underscores only.
/// </summary>
public static partial class TaskIdValidator
{
    /// <summary>
    /// Gets the description of a valid identifier.
    /// </summary>
    public const string ExpectedFormat = "1 to 64 letters, digits, hyphens and underscores, starting with a letter or a digit";

    /// <summary>
    /// Determines whether the text is a valid task identifier.
    /// </summary>
    /// <param name="id">The identifier to check.</param>
    /// <returns><see langword="true"/> when the identifier is valid.</returns>
    public static bool IsValid(string? id) => id is not null && identifierPattern().IsMatch(id);

    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9_-]{0,63}\z")]
    private static partial Regex identifierPattern();
}
