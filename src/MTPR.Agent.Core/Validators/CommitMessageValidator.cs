using System.Text.RegularExpressions;

namespace MTPR.Agent.Core.Validators;

/// <summary>
/// Checks that a commit subject follows the <c>type(scope): summary</c> format of the commit guide.
/// </summary>
public static partial class CommitMessageValidator
{
    /// <summary>
    /// Gets the human readable description of the accepted format.
    /// </summary>
    public const string ExpectedFormat = "type(scope): summary, where type is feat, fix, test, docs, refactor, chore, perf or style";

    /// <summary>
    /// Determines whether the first line of the message matches the expected format.
    /// </summary>
    /// <param name="message">The full commit message.</param>
    /// <returns><see langword="true"/> when the subject is valid.</returns>
    public static bool IsValid(string message) =>
        subjectPattern().IsMatch(message.Split('\n')[0].TrimEnd('\r'));

    [GeneratedRegex(@"^(feat|fix|test|docs|refactor|chore|perf|style)(\([\w.\-]+\))?: \S.*$")]
    private static partial Regex subjectPattern();
}
