using System.Net;
using MTPR.Agent.Client;

namespace MTPR.Agent.Service.Tests;

public sealed class AccessTests : ServiceTest
{
    [Fact]
    public async Task Service_Should_RefuseARequestWithoutTheSecret()
    {
        using var anonymous = RawClient(authorized: false);
        using var response = await anonymous.GetAsync("v1/service", Token);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await response.Content.ReadAsStringAsync(Token)).Should().Be("""{"error":"The request needs the secret of the agent service."}""");

        using AgentServiceClient wrong = new(Host.Handshake with { Secret = "a-guess" }, "tests");
        var act = () => wrong.GetServiceAsync(Token);

        (await act.Should().ThrowAsync<AgentServiceException>()).Which.Status.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Service_Should_RefuseThePageOfAnotherSite()
    {
        using var http = RawClient();
        using HttpRequestMessage request = new(HttpMethod.Post, "v1/service/stop");

        request.Headers.Add("Origin", "https://attacker.example");

        using var response = await http.SendAsync(request, Token);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        Host.StopRequested.IsCompleted.Should().BeFalse();
    }

    [Fact]
    public async Task Service_Should_RefuseARequestUnderAnotherHostName_AndAnswerOneUnderLocalhost()
    {
        using var http = RawClient();
        using HttpRequestMessage foreign = new(HttpMethod.Get, "v1/service");
        using HttpRequestMessage local = new(HttpMethod.Get, "v1/service");

        foreign.Headers.Host = "attacker.example";
        local.Headers.Host = $"localhost:{Host.Handshake.Address.Port}";

        using var refused = await http.SendAsync(foreign, Token);
        using var answered = await http.SendAsync(local, Token);

        refused.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        answered.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Service_Should_RefuseAClientNameThatTheAuditLogCannotRecord()
    {
        using var http = RawClient();
        using HttpRequestMessage request = new(HttpMethod.Get, "v1/service");

        request.Headers.Add(ServiceProtocol.ClientHeader, "a client with spaces!");

        using var response = await http.SendAsync(request, Token);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync(Token)).Should().Contain("The name of a client in the header X-MTPR-Client consists of 1 to 64 letters");
    }
}
