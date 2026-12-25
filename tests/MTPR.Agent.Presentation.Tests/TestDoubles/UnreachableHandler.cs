namespace MTPR.Agent.Presentation.Tests.TestDoubles;

/// <summary>
/// Fails every request as a network does that cannot reach the service.
/// </summary>
public sealed class UnreachableHandler : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        throw new HttpRequestException("No connection could be made.");
}
