namespace MTPR.Agent.Evaluation.Tests.TestDoubles;

/// <summary>
/// Stands in for the network: it answers every request as the test says.
/// </summary>
/// <param name="respond">Answers a request.</param>
internal sealed class StubHttpHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond) : HttpMessageHandler
{
    /// <summary>
    /// Gets the requests in the order in which they were sent, each with its authorization header.
    /// </summary>
    public List<(string Address, string? Authorization)> Requests { get; } = [];

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add((request.RequestUri!.ToString(), request.Headers.Authorization?.ToString()));

        return respond(request, cancellationToken);
    }
}
