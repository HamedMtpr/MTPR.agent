using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace MTPR.Agent.Presentation.Tests.TestDoubles;

/// <summary>
/// The line between the application and a running service. A test holds requests on it, so that they get no answer, as with a service
/// that does not answer; or it cuts the line for them, as a network does that cannot reach the service. It can also cut the line for the
/// answers alone, or let the service fail after its work, so that the application does not learn what the service has done.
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
    /// Gets or sets a value indicating whether a request that is held reaches the service, which does what it asks for, so that only the answer waits.
    /// </summary>
    public bool HoldsAnswers { get; set; }

    /// <summary>
    /// Gets how many requests and answers waited so far.
    /// </summary>
    public int Held { get; private set; }

    /// <summary>
    /// Gets or sets which requests do not reach the service. A request that was held is asked about when it goes on.
    /// </summary>
    public Predicate<HttpRequestMessage> Cuts { get; set; } = _ => false;

    /// <summary>
    /// Gets or sets which requests reach the service, which does what they ask for, while the answers do not come back.
    /// </summary>
    public Predicate<HttpRequestMessage> Loses { get; set; } = _ => false;

    /// <summary>
    /// Gets or sets which requests are answered with a failure of the service after it did what they ask for.
    /// </summary>
    public Predicate<HttpRequestMessage> Fails { get; set; } = _ => false;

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

    /// <summary>
    /// Chooses the requests to a path that only read something.
    /// </summary>
    /// <param name="end">The end of the path, such as <c>/settings</c>.</param>
    public static Predicate<HttpRequestMessage> Reading(string end) => request => request.Method == HttpMethod.Get && To(end)(request);

    /// <summary>
    /// Chooses the requests to a path that change something.
    /// </summary>
    /// <param name="end">The end of the path, such as <c>/settings</c>.</param>
    public static Predicate<HttpRequestMessage> Changing(string end) => request => request.Method != HttpMethod.Get && To(end)(request);

    /// <summary>
    /// Holds some of the requests from now on, and says when the first of them is on its way. A test that waits for that does something at a
    /// moment that is always the same one, however fast the machine is.
    /// </summary>
    /// <param name="held">Chooses the requests.</param>
    /// <returns>A task that completes when the first of the requests is held, and what lets them all go.</returns>
    public (Task Leaving, TaskCompletionSource Going) Hold(Predicate<HttpRequestMessage> held)
    {
        TaskCompletionSource leaving = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource going = new(TaskCreationOptions.RunContinuationsAsynchronously);

        Release = going.Task;
        Holds = request =>
        {
            if (!held(request))
            {
                return false;
            }

            leaving.TrySetResult();

            return true;
        };

        return (leaving.Task, going);
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.Method != HttpMethod.Get)
        {
            var body = await (request.Content?.ReadAsStringAsync(cancellationToken) ?? Task.FromResult(string.Empty));

            Changes.Add($"{request.Method} {request.RequestUri!.AbsolutePath} {body}".TrimEnd());
        }

        // The test can hold other requests by the time that the service answers this one.
        var (isHeld, release) = (Holds(request), Release);

        if (isHeld && !HoldsAnswers)
        {
            await holdAsync(release, cancellationToken);
        }

        if (Cuts(request))
        {
            throw new HttpRequestException("No connection could be made.");
        }

        request.RequestUri = Leads(request.RequestUri!);

        var response = await base.SendAsync(request, cancellationToken);

        if (Loses(request))
        {
            response.Dispose();

            throw new HttpRequestException("The connection ended before the answer came.");
        }

        if (Fails(request))
        {
            response.Dispose();

            return new(HttpStatusCode.InternalServerError) { RequestMessage = request };
        }

        if (isHeld && HoldsAnswers)
        {
            await holdAsync(release, cancellationToken);
        }

        if (Lacks is { } field
            && response.Content.Headers.ContentType?.MediaType == "application/json"
            && await response.Content.ReadFromJsonAsync<JsonNode>(cancellationToken) is { } answer)
        {
            (answer as JsonObject)?.Remove(field);
            response.Content = JsonContent.Create(answer);
        }

        return response;
    }

    private Task holdAsync(Task release, CancellationToken cancellationToken)
    {
        Held++;

        return release.WaitAsync(cancellationToken);
    }
}
