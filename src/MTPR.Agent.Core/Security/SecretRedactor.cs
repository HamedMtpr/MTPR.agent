using System.IO.Enumeration;

namespace MTPR.Agent.Core.Security;

/// <summary>
/// Removes the secrets that the host knows from text before the text leaves the agent:
/// before a tool result is sent to the model, and before anything is written to the execution log or the audit log.
/// The key of a provider is removed from what its service says about a failure as well.
/// </summary>
public sealed class SecretRedactor
{
    /// <summary>
    /// The text that takes the place of a secret.
    /// </summary>
    public const string Replacement = "[secret removed]";

    /// <summary>
    /// The smallest number of characters of a value that is treated as a secret. A shorter value occurs in ordinary text by chance.
    /// </summary>
    public const int MinSecretLength = 8;

    /// <summary>
    /// Gets a redactor that knows no secret and changes nothing.
    /// </summary>
    public static SecretRedactor None { get; } = new([]);

    /// <summary>
    /// Gets the patterns for the names of environment variables whose values are secrets by default.
    /// </summary>
    public static IReadOnlyList<string> DefaultVariablePatterns { get; } =
        ["*KEY*", "*TOKEN*", "*SECRET*", "*PASSWORD*", "*PASSWD*", "*CREDENTIAL*", "*CONNECTIONSTRING*"];

    private readonly string[] secrets;
    private readonly string[] secretLines;

    /// <summary>
    /// Creates a redactor for the given secrets.
    /// </summary>
    /// <param name="secrets">The secret values. Values with fewer than <see cref="MinSecretLength"/> characters are ignored.</param>
    public SecretRedactor(IEnumerable<string> secrets)
    {
        ArgumentNullException.ThrowIfNull(secrets);

        // A secret that contains another one is replaced first, so that no part of it stays behind.
        this.secrets =
        [
            .. secrets
                .Where(secret => secret is not null && secret.Trim().Length >= MinSecretLength)
                .Select(secret => secret.Trim())
                .Distinct(StringComparer.Ordinal)
                .OrderByDescending(secret => secret.Length)
        ];
        secretLines =
        [
            .. this.secrets
                .SelectMany(secret => secret.Split('\n', StringSplitOptions.TrimEntries))
                .Where(line => line.Length >= MinSecretLength)
                .Distinct(StringComparer.Ordinal)
                .OrderByDescending(line => line.Length)
        ];
    }

    /// <summary>
    /// Gets the number of secrets that the redactor knows.
    /// </summary>
    public int Count => secrets.Length;

    /// <summary>
    /// Creates a redactor for the values of the environment variables whose names look like the names of secrets.
    /// </summary>
    /// <param name="environment">The environment variables of the agent.</param>
    /// <param name="variablePatterns">
    /// Patterns for the names, in which <c>*</c> stands for any characters; <see cref="DefaultVariablePatterns"/> when omitted.
    /// </param>
    /// <returns>The redactor.</returns>
    public static SecretRedactor FromEnvironment(
        IEnumerable<KeyValuePair<string, string>> environment,
        IEnumerable<string>? variablePatterns = null)
    {
        ArgumentNullException.ThrowIfNull(environment);

        var patterns = (variablePatterns ?? DefaultVariablePatterns).ToList();

        return new(environment
            .Where(variable => patterns.Any(pattern => FileSystemName.MatchesSimpleExpression(pattern, variable.Key, ignoreCase: true)))
            .Select(variable => variable.Value));
    }

    /// <summary>
    /// Replaces every secret in a text.
    /// </summary>
    /// <param name="text">The text that is about to leave the agent.</param>
    /// <returns>The text without the secrets.</returns>
    public string Redact(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        return replace(text, secrets);
    }

    /// <summary>
    /// Replaces every secret in a text in which the lines of a secret do not follow each other as they do in the secret, such as a difference,
    /// where every line starts with a mark. Of a secret with several lines, every line is replaced that has at least <see cref="MinSecretLength"/>
    /// characters.
    /// </summary>
    /// <param name="text">The text that is about to leave the agent.</param>
    /// <returns>The text without the secrets.</returns>
    public string RedactLines(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        return replace(text, secretLines);
    }

    private static string replace(string text, string[] values)
    {
        foreach (var value in values)
        {
            text = text.Replace(value, Replacement, StringComparison.Ordinal);
        }

        return text;
    }
}
