using System.Net;
using System.Text;

namespace MTPR.Agent.Service.Tests.TestDoubles;

/// <summary>
/// Answers every request with the same status and body, or fails it as a network that cannot be reached.
/// </summary>
public sealed class StubHandler(HttpStatusCode status, string body, bool unreachable = false) : HttpMessageHandler
{
    public int Requests { get; private set; }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests++;

        return unreachable
            ? throw new HttpRequestException("No connection could be made.")
            : Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
    }
}
