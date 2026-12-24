namespace MTPR.Agent.Presentation.Tests.TestDoubles;

/// <summary>
/// The line between the application and a running service. A test holds requests on it, so that they get no answer, as with a service
/// that does not answer; or it cuts the line for them, as a network does that cannot reach the service.
/// </summary>
public sealed class LineHandler() : DelegatingHandler(new SocketsHttpHandler())
{
    /// <summary>
    /// Gets or sets which requests get no answer until the application gives them up.
    /// </summary>
    public Predicate<HttpRequestMessage> Holds { get; set; } = _ => false;

    /// <summary>
    /// Gets or sets which requests do not reach the service.
    /// </summary>
    public Predicate<HttpRequestMessage> Cuts { get; set; } = _ => false;

    /// <summary>
    /// Chooses the requests to a path, whatever session they belong to.
    /// </summary>
    /// <param name="end">The end of the path, such as <c>/events</c>.</param>
    public static Predicate<HttpRequestMessage> To(string end) => request => request.RequestUri!.AbsolutePath.EndsWith(end, StringComparison.Ordinal);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (Holds(request))
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        }

        if (Cuts(request))
        {
            throw new HttpRequestException("No connection could be made.");
        }

        return await base.SendAsync(request, cancellationToken);
    }
}
