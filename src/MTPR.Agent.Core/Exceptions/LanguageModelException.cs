using System.Text.Json;
using MTPR.Agent.Core.Builders;
using MTPR.Agent.Core.Security;

namespace MTPR.Agent.Core.Exceptions;

/// <summary>
/// Raised when a language model call fails.
/// </summary>
public sealed class LanguageModelException : Exception
{
    // What a service says about a failure is a sentence or two. A longer text is cut off, so that a page of a gateway does not fill the log.
    private const int maxServiceMessageCharacters = 500;

    /// <summary>
    /// Initializes a new instance without a status code.
    /// </summary>
    /// <param name="message">Description of the failure.</param>
    public LanguageModelException(string message)
        : base(message)
    {
    }

    /// <summary>
    /// Initializes a new instance that wraps another exception.
    /// </summary>
    /// <param name="message">Description of the failure.</param>
    /// <param name="innerException">The exception that caused the failure.</param>
    public LanguageModelException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>
    /// Initializes a new instance for a failed provider response.
    /// </summary>
    /// <param name="message">Description of the failure.</param>
    /// <param name="statusCode">HTTP status code returned by the provider.</param>
    public LanguageModelException(string message, int statusCode)
        : base(message)
    {
        StatusCode = statusCode;
    }

    /// <summary>
    /// Initializes a new instance for a failed provider response that says when the request can be sent again.
    /// </summary>
    /// <param name="message">Description of the failure.</param>
    /// <param name="statusCode">HTTP status code returned by the provider.</param>
    /// <param name="retryAfter">How long the provider asks to wait before the request is sent again, when it says so.</param>
    public LanguageModelException(string message, int statusCode, TimeSpan? retryAfter)
        : base(message)
    {
        StatusCode = statusCode;
        RetryAfter = retryAfter;
    }

    /// <summary>
    /// Gets the HTTP status code returned by the provider, when available.
    /// </summary>
    public int? StatusCode { get; }

    /// <summary>
    /// Gets how long the provider asks to wait before the request is sent again, when it says so.
    /// </summary>
    public TimeSpan? RetryAfter { get; }

    /// <summary>
    /// Creates the exception for a response that reports a failure, with its status code and with the wait that its <c>Retry-After</c> header asks for.
    /// The body of the response is not read; <see cref="FromResponseAsync"/> reads what the service says there.
    /// </summary>
    /// <param name="provider">The name of the provider, for the message.</param>
    /// <param name="response">The response of the provider.</param>
    /// <param name="timeProvider">The clock that a date in the header is compared with; the system clock when omitted.</param>
    /// <returns>The exception to throw.</returns>
    public static LanguageModelException FromResponse(string provider, HttpResponseMessage response, TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(response);

        return create(provider, response, said: null, waitInHeader(response, timeProvider));
    }

    /// <summary>
    /// Creates the exception for a response that reports a failure: with its status code, with what the service says about the failure
    /// in the body of the response, and with the wait that the service asks for.
    /// </summary>
    /// <param name="provider">The name of the provider, for the message.</param>
    /// <param name="response">The response of the provider. Its body is read.</param>
    /// <param name="key">
    /// The key that the request carried, or <see langword="null"/> when it carried none. A service can repeat the key that it refuses, and the
    /// message becomes the outcome of a run, which is shown, stored and told to the model that goes on with the conversation. So the key is
    /// removed from what the service says.
    /// </param>
    /// <param name="cancellationToken">Token used to cancel the reading of the body.</param>
    /// <param name="waitInBody">
    /// Reads the wait from the body of the response, for a service that names it there and not in the <c>Retry-After</c> header.
    /// It is given the body when the body is a JSON object.
    /// </param>
    /// <param name="timeProvider">The clock that a date in the header is compared with; the system clock when omitted.</param>
    /// <returns>The exception to throw.</returns>
    public static async Task<LanguageModelException> FromResponseAsync(
        string provider,
        HttpResponseMessage response,
        string? key,
        CancellationToken cancellationToken,
        Func<JsonElement, TimeSpan?>? waitInBody = null,
        TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(response);

        var body = await readBodyAsync(response, cancellationToken);
        var wait = waitInHeader(response, timeProvider) ?? (body is { } read ? waitInBody?.Invoke(read) : null);

        return create(provider, response, messageOf(body, key), wait);
    }

    private static LanguageModelException create(string provider, HttpResponseMessage response, string? said, TimeSpan? wait)
    {
        var statusCode = (int)response.StatusCode;

        return new(
            said is null ? $"{provider} request failed with status {statusCode}." : $"{provider} request failed with status {statusCode}: {said}",
            statusCode,
            wait > TimeSpan.Zero ? wait : null);
    }

    private static TimeSpan? waitInHeader(HttpResponseMessage response, TimeProvider? timeProvider)
    {
        var header = response.Headers.RetryAfter;

        return header?.Delta ?? (header?.Date - (timeProvider ?? TimeProvider.System).GetUtcNow());
    }

    /// <returns>The body of the response when it is a JSON object, which is how a service describes a failure; otherwise <see langword="null"/>.</returns>
    private static async Task<JsonElement?> readBodyAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            var body = JsonElement.Parse(await response.Content.ReadAsStringAsync(cancellationToken));

            return body.ValueKind == JsonValueKind.Object ? body : null;
        }
        catch (Exception exception) when (exception is JsonException or HttpRequestException or IOException)
        {
            // A gateway in front of a service answers with a page, and the body of a failed response can break off. The status is still known.
            return null;
        }
    }

    /// <returns>
    /// What the service says about the failure, without the key, on one line and within a limit; <see langword="null"/> when it says nothing that
    /// can be read.
    /// </returns>
    private static string? messageOf(JsonElement? body, string? key)
    {
        if (body is not { } root || !root.TryGetProperty("error", out var error))
        {
            return null;
        }

        // The services describe a failure in an error object with a message. Some servers that speak the protocol of OpenAI send the message itself.
        var said = error.ValueKind == JsonValueKind.Object && error.TryGetProperty("message", out var message) ? message : error;

        if (said.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(said.GetString()))
        {
            return null;
        }

        // The key goes before the text is shortened, because half a key would not be found any more.
        var redactor = key is null ? SecretRedactor.None : new SecretRedactor([key]);

        return ContextText.Shorten(ContextText.SingleLine(redactor.Redact(said.GetString()!)), maxServiceMessageCharacters);
    }
}
