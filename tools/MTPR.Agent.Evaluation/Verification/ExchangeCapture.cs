namespace MTPR.Agent.Evaluation.Verification;

/// <summary>
/// Keeps what a provider of the agent sent and what the service answered, on the way of the request. A provider reports a failure
/// by its status alone, so what the service said about it is read here.
/// </summary>
/// <param name="inner">Sends the request.</param>
internal sealed class ExchangeCapture(HttpMessageHandler inner) : DelegatingHandler(inner)
{
    /// <summary>
    /// Gets the method and the address of the last request.
    /// </summary>
    public string Request { get; private set; } = string.Empty;

    /// <summary>
    /// Gets the media type of the last answer; empty when the answer named none.
    /// </summary>
    public string MediaType { get; private set; } = string.Empty;

    /// <summary>
    /// Gets the text of the last answer; empty when no answer arrived.
    /// </summary>
    public string Body { get; private set; } = string.Empty;

    /// <inheritdoc />
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Request = $"{request.Method} {request.RequestUri}";
        MediaType = string.Empty;
        Body = string.Empty;

        var response = await base.SendAsync(request, cancellationToken);

        // The content is kept in memory, so the provider reads it again after this.
        await response.Content.LoadIntoBufferAsync(cancellationToken);
        MediaType = $"{response.Content.Headers.ContentType?.MediaType}";
        Body = await response.Content.ReadAsStringAsync(cancellationToken);

        return response;
    }
}
