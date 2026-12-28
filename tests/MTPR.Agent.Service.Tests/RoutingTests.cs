using System.Net;
using System.Net.Http.Json;
using System.Text;
using MTPR.Agent.Client;

namespace MTPR.Agent.Service.Tests;

public sealed class RoutingTests : ServiceTest
{
    [Theory]
    [InlineData("")]
    [InlineData("v2/service")]
    [InlineData("v1")]
    [InlineData("v1/unknown")]
    [InlineData("v1/service/providers/gapgpt")]
    [InlineData("v1/workspace/session")]
    [InlineData("v1/sessions/session-1/unknown")]
    [InlineData("v1/sessions/session-1/runs/run-1/approvals")]
    [InlineData("v1/sessions/session-1/runs/run-1/approvals/a/b")]
    public async Task Service_Should_AnswerAPathThatItDoesNotKnowWithNotFound(string path)
    {
        using var http = RawClient();
        using var response = await http.GetAsync(path, Token);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await response.Content.ReadAsStringAsync(Token)).Should().Contain("The agent service has no such path. The paths of the protocol start with /v1/.");
    }

    [Theory]
    [InlineData("DELETE", "v1/service")]
    [InlineData("GET", "v1/service/stop")]
    [InlineData("POST", "v1/service/providers")]
    [InlineData("GET", "v1/service/providers/gapgpt/key")]
    [InlineData("GET", "v1/service/provider")]
    [InlineData("GET", "v1/service/check")]
    [InlineData("DELETE", "v1/settings")]
    [InlineData("POST", "v1/workspace")]
    [InlineData("PUT", "v1/sessions")]
    [InlineData("POST", "v1/sessions/session-1")]
    [InlineData("GET", "v1/sessions/session-1/release")]
    [InlineData("POST", "v1/sessions/session-1/settings")]
    [InlineData("POST", "v1/sessions/session-1/events")]
    [InlineData("GET", "v1/sessions/session-1/runs")]
    [InlineData("DELETE", "v1/sessions/session-1/runs/run-1")]
    [InlineData("GET", "v1/sessions/session-1/runs/run-1/stop")]
    [InlineData("GET", "v1/sessions/session-1/runs/run-1/approvals/run-1-approval-1")]
    public async Task Service_Should_RefuseAMethodThatAPathDoesNotTake(string method, string path)
    {
        using var http = RawClient();
        using HttpRequestMessage request = new(new HttpMethod(method), path);
        using var response = await http.SendAsync(request, Token);

        response.StatusCode.Should().Be(HttpStatusCode.MethodNotAllowed);
        (await response.Content.ReadAsStringAsync(Token)).Should().Contain("The path does not take requests of this method.");
    }

    [Theory]
    [InlineData("", "The body of the request cannot be read.")]
    [InlineData("null", "The body of the request is empty.")]
    [InlineData("{}", "The body of the request cannot be read.")]
    [InlineData("""{"workspace":null}""", "The body of the request cannot be read.")]
    [InlineData("""{"workspace":""", "The body of the request cannot be read.")]
    public async Task Service_Should_RefuseABodyThatItCannotRead(string body, string message)
    {
        using var http = RawClient();
        using StringContent content = new(body, Encoding.UTF8, "application/json");
        using var response = await http.PostAsync("v1/sessions", content, Token);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync(Token)).Should().Contain(message);
    }

    [Theory]
    [InlineData("v1/workspace", "")]
    [InlineData("v1/workspace?path=", "")]
    [InlineData("v1/workspace?path=workspace", "workspace")]
    public async Task Service_Should_RefuseAWorkspaceWithoutAFullPath(string path, string named)
    {
        using var http = RawClient();
        using var response = await http.GetAsync(path, Token);
        var refused = await response.Content.ReadFromJsonAsync<ErrorInfo>(ServiceProtocol.Json, Token);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        refused!.Error.Should().Be($"The workspace '{named}' is not given as a full path on the machine of the service.");
    }

    [Theory]
    [InlineData("", "The body of the request cannot be read.")]
    [InlineData("null", "The body of the request is empty.")]
    [InlineData("[]", "The body of the request cannot be read.")]
    [InlineData("""{"model":"first","model":"second"}""", "The body of the request cannot be read.")]
    [InlineData("""{"permissions":{"mode":"automatic","mode":"default"}}""", "The body of the request cannot be read.")]
    public async Task Service_Should_RefuseSettingsThatItCannotRead(string body, string message)
    {
        var session = await OpenAsync();
        using var http = RawClient();

        foreach (var path in (string[])["v1/settings", $"v1/sessions/{session.Id}/settings"])
        {
            foreach (var method in (HttpMethod[])[HttpMethod.Put, HttpMethod.Patch])
            {
                using HttpRequestMessage request = new(method, path) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
                using var response = await http.SendAsync(request, Token);

                response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
                (await response.Content.ReadAsStringAsync(Token)).Should().Contain(message);
            }
        }

        (await Client.GetSettingsAsync(Token)).Changes.Should().BeEmpty();
        (await Client.GetSessionSettingsAsync(session.Id, Token)).Changes.Should().BeEmpty();
    }

    [Fact]
    public async Task Service_Should_UnderstandEscapedNamesInPaths()
    {
        var session = await OpenAsync();

        (await Client.GetSessionAsync(session.Id, Token)).Id.Should().Be(session.Id);

        using var http = RawClient();
        using var escaped = await http.GetAsync("v1/sessions/session%2D1", Token);
        using var other = await http.GetAsync("v1/sessions/session%201", Token);

        escaped.StatusCode.Should().Be(HttpStatusCode.OK);
        other.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
