using System.Text;
using System.Text.RegularExpressions;

namespace MTPR.Agent.Core.Security;

/// <summary>
/// A pattern of a permission rule. In a pattern for paths <c>*</c> stands for any characters of one path segment,
/// <c>?</c> for one of them and <c>**</c> for any number of segments. In a pattern for other text <c>*</c> stands for any characters
/// and <c>?</c> for one. Letters are compared without case on every platform.
/// </summary>
internal sealed class GlobPattern
{
    // Without backtracking the time of a match grows only with the length of the text, whatever the pattern of a rule looks like.
    private const RegexOptions options =
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline | RegexOptions.NonBacktracking;

    private readonly Regex expression;

    private GlobPattern(string expression)
    {
        this.expression = new(expression, options);
    }

    public static GlobPattern ForText(string pattern)
    {
        var expression = new StringBuilder("^");

        foreach (var character in pattern)
        {
            expression.Append(character switch
            {
                '*' => ".*",
                '?' => ".",
                _ => Regex.Escape(character.ToString())
            });
        }

        return new(expression.Append(@"\z").ToString());
    }

    public static GlobPattern ForPath(string pattern)
    {
        var normalized = NormalizePath(pattern);
        var expression = new StringBuilder("^");
        var index = 0;

        while (index < normalized.Length)
        {
            if (startsAt(normalized, index, "**/"))
            {
                // Any number of leading segments, also none.
                expression.Append("(?:.*/)?");
                index += 3;
            }
            else if (startsAt(normalized, index, "/**") && index + 3 == normalized.Length)
            {
                // The directory itself and everything below it.
                expression.Append("(?:/.*)?");
                index += 3;
            }
            else if (startsAt(normalized, index, "**"))
            {
                expression.Append(".*");
                index += 2;
            }
            else
            {
                expression.Append(normalized[index] switch
                {
                    '*' => "[^/]*",
                    '?' => "[^/]",
                    _ => Regex.Escape(normalized[index].ToString())
                });
                index++;
            }
        }

        return new(expression.Append(@"\z").ToString());
    }

    /// <returns>The path with forward slashes and without a leading <c>./</c> or a trailing slash.</returns>
    public static string NormalizePath(string path)
    {
        var normalized = path.Replace('\\', '/');

        while (normalized.StartsWith("./", StringComparison.Ordinal))
        {
            normalized = normalized[2..];
        }

        return normalized.Length > 1 ? normalized.TrimEnd('/') : normalized;
    }

    public bool IsMatch(string value) => expression.IsMatch(value);

    private static bool startsAt(string text, int index, string part) =>
        string.CompareOrdinal(text, index, part, 0, part.Length) == 0;
}
