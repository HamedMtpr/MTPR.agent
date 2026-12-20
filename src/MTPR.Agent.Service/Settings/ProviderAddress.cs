namespace MTPR.Agent.Service.Settings;

/// <summary>
/// Reads the address of the service of a provider, as a user writes it.
/// </summary>
internal static class ProviderAddress
{
    /// <summary>
    /// Reads an address.
    /// </summary>
    /// <param name="text">The address as it was written, with or without the slash at its end.</param>
    /// <returns>The address, or <see langword="null"/> when the text is no address of a service on HTTP or HTTPS.</returns>
    public static Uri? Parse(string text)
    {
        // The path of a call is appended to the address, which works only behind a slash.
        var named = text.EndsWith('/') ? text : text + "/";

        return Uri.TryCreate(named, UriKind.Absolute, out var address) && address.Scheme is "http" or "https" ? address : null;
    }

    /// <summary>
    /// Says why a text was refused.
    /// </summary>
    /// <param name="text">The text that is no address.</param>
    /// <returns>The message for the user.</returns>
    public static string ProblemOf(string text) => $"The address '{text}' is no address of a service on HTTP or HTTPS.";
}
