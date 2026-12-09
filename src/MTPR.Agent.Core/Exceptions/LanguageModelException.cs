namespace MTPR.Agent.Core.Exceptions;

/// <summary>
/// Raised when a language model call fails.
/// </summary>
public sealed class LanguageModelException : Exception
{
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
    /// </summary>
    /// <param name="provider">The name of the provider, for the message.</param>
    /// <param name="response">The response of the provider.</param>
    /// <param name="timeProvider">The clock that a date in the header is compared with; the system clock when omitted.</param>
    /// <returns>The exception to throw.</returns>
    public static LanguageModelException FromResponse(string provider, HttpResponseMessage response, TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(response);

        var statusCode = (int)response.StatusCode;
        var header = response.Headers.RetryAfter;
        var wait = header?.Delta ?? (header?.Date - (timeProvider ?? TimeProvider.System).GetUtcNow());

        return new(
            $"{provider} request failed with status {statusCode}.",
            statusCode,
            wait > TimeSpan.Zero ? wait : null);
    }
}
