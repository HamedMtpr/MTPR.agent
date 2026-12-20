namespace MTPR.Agent.Presentation.Tests.TestDoubles;

/// <summary>
/// Holds every command until the test lets it go, and then fails it as a network does that cannot reach the service.
/// The events of a session cannot be reached at all. A test reads with it what the application shows while a request is on its way.
/// </summary>
public sealed class GatedHandler : HttpMessageHandler
{
    private readonly SemaphoreSlim gate = new(0);

    /// <summary>
    /// Lets the command go that waits, or the next one.
    /// </summary>
    public void Release() => gate.Release();

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.Method != HttpMethod.Get)
        {
            await gate.WaitAsync(cancellationToken);
        }

        throw new HttpRequestException("No connection could be made.");
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            gate.Dispose();
        }

        base.Dispose(disposing);
    }
}
