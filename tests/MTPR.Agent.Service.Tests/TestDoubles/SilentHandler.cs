namespace MTPR.Agent.Service.Tests.TestDoubles;

/// <summary>
/// Gives no request an answer, as a service that takes requests and does nothing with them.
/// </summary>
public sealed class SilentHandler : HttpMessageHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);

        throw new InvalidOperationException("A delay without end ended.");
    }
}
