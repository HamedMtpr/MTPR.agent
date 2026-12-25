using MTPR.Agent.Core.Security;

namespace MTPR.Agent.Service.Settings;

/// <summary>
/// Decides whether the service can use a key of a provider. The agent removes a secret from what it sends to the model and from what
/// it records only when it knows that the value is one, so the service takes no key that the agent could not keep to itself.
/// </summary>
internal static class ProviderKey
{
    /// <summary>
    /// Reads the key that an environment variable holds.
    /// </summary>
    /// <param name="variable">The name of the variable.</param>
    /// <param name="environment">The environment variables of the service.</param>
    /// <returns>
    /// The key, or <see langword="null"/> when the variable is not set, when its value is too short for a secret, or when its name
    /// is not the name of a secret.
    /// </returns>
    public static string? InVariable(string variable, IReadOnlyDictionary<string, string> environment)
    {
        var key = environment.GetValueOrDefault(variable, string.Empty);

        return SecretRedactor.FromEnvironment([new(variable, key)]).Count == 1 ? key : null;
    }

    /// <summary>
    /// Says why an environment variable was refused.
    /// </summary>
    /// <param name="variable">The name of the variable.</param>
    /// <returns>The message for the user.</returns>
    public static string ProblemOfVariable(string variable) =>
        $"The environment variable '{variable}' does not hold a key that the agent would keep to itself: it is not set, its value has fewer than "
        + $"{SecretRedactor.MinSecretLength} characters, or its name does not contain a word such as KEY, TOKEN or SECRET.";

    /// <summary>
    /// Says why a key that a client sent cannot be used.
    /// </summary>
    /// <param name="key">The key, without the spaces around it.</param>
    /// <returns>The message for the user, or <see langword="null"/> when the key can be used.</returns>
    public static string? ProblemOf(string key)
    {
        if (key.Length < SecretRedactor.MinSecretLength)
        {
            return $"A key has at least {SecretRedactor.MinSecretLength} characters. The agent could not keep a shorter one out of what it sends and records.";
        }

        // A key travels in a header of the request to the provider, which takes neither spaces nor line breaks nor letters outside ASCII.
        return key.All(character => character is > ' ' and <= '~')
            ? null
            : "A key consists of letters, digits and signs of ASCII, without spaces and line breaks.";
    }
}
