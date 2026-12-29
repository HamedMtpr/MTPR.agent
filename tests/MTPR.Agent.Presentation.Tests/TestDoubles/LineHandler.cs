using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace MTPR.Agent.Presentation.Tests.TestDoubles;

/// <summary>
/// The line between the application and a running service. A test holds requests on it, so that they get no answer, as with a service
/// that does not answer; or it cuts the line for them, as a network does that cannot reach the service.
/// </summary>
public sealed class LineHandler() : DelegatingHandler(new SocketsHttpHandler())
{
    /// <summary>
    /// Gets or sets which requests get no answer before <see cref="Release"/> completes, or before the application gives them up.
    /// </summary>
    public Predicate<HttpRequestMessage> Holds { get; set; } = _ => false;

    /// <summary>
    /// Gets or sets what lets the requests go that are held; nothing does unless the test says so.
    /// </summary>
    public Task Release { get; set; } = new TaskCompletionSource().Task;

    /// <summary>
    /// Gets or sets which requests do not reach the service. A request that was held is asked about when it goes on.
    /// </summary>
    public Predicate<HttpRequestMessage> Cuts { get; set; } = _ => false;

    /// <summary>
    /// Gets or sets where a request leads. A service answers a path that it does not know as one of an earlier version answers a request that
    /// was added later, so a test that leads a request there shows how the application gets on with such a service.
    /// </summary>
    public Func<Uri, Uri> Leads { get; set; } = address => address;

    /// <summary>
    /// Gets or sets the field that the answers of the service do not have, as those of an earlier version do not have one that was added later.
    /// </summary>
    public string? Lacks { get; set; }

    /// <summary>
    /// Gets the requests that change something in the service, in the order in which the application sent them: the method, the path and the body.
    /// </summary>
    public List<string> Changes { get; } = [];

    /// <summary>
    /// Chooses the requests to a path, whatever session they belong to.
    /// </summary>
    /// <param name="end">The end of the path, such as <c>/events</c>.</param>
    public static Predicate<HttpRequestMessage> To(string end) => request => request.RequestUri!.AbsolutePath.EndsWith(end, StringComparison.Ordinal);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.Method != HttpMethod.Get)
        {
            var body = await (request.Content?.ReadAsStringAsync(cancellationToken) ?? Task.FromResult(string.Empty));

            Changes.Add($"{request.Method} {request.RequestUri!.AbsolutePath} {body}".TrimEnd());
        }

        if (Holds(request))
        {
            await Release.WaitAsync(cancellationToken);
        }

        if (Cuts(request))
        {
            throw new HttpRequestException("No connection could be made.");
        }

        request.RequestUri = Leads(request.RequestUri!);

        var response = await base.SendAsync(request, cancellationToken);

        if (Lacks is { } field
            && response.Content.Headers.ContentType?.MediaType == "application/json"
            && await response.Content.ReadFromJsonAsync<JsonNode>(cancellationToken) is { } answer)
        {
            (answer as JsonObject)?.Remove(field);
            response.Content = JsonContent.Create(answer);
        }

        return response;
    }
}
