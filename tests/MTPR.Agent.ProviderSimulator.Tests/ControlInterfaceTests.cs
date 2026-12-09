using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using MTPR.Agent.Core.Models;
using MTPR.Agent.ProviderSimulator.Models;
using MTPR.Agent.ProviderSimulator.Recordings;

namespace MTPR.Agent.ProviderSimulator.Tests;

/// <summary>
/// The control interface over HTTP, as a program that is no client of this repository uses it.
/// </summary>
public sealed class ControlInterfaceTests : SimulatorTest
{
    [Fact]
    public async Task Status_Should_NameTheAddressesForTheProviders()
    {
        var simulator = await StartAsync(Options with { RunName = "status" });
        var client = ClientOf(simulator);
        var address = simulator.Address.ToString().TrimEnd('/');

        var actual = await client.StatusAsync(Token);

        actual.Address.Should().Be(address);
        actual.Database.Should().Be(simulator.DatabasePath);
        actual.Run.Should().Be("status");
        actual.Waiting.Should().Be(0);
        actual.Providers.Should().Equal(new Dictionary<string, string>
        {
            ["openai"] = $"{address}/openai/v1/",
            ["gapgpt"] = $"{address}/gapgpt/v1/",
            ["openai-compatible"] = $"{address}/openai-compatible/v1/",
            ["local"] = $"{address}/local/v1/",
            ["anthropic"] = $"{address}/anthropic/v1/",
            ["google"] = $"{address}/google/v1beta/",
        });
        ProviderProfile.All.Should().OnlyContain(profile => simulator.UrlOf(profile) == actual.Providers[profile.Name]);
    }

    [Fact]
    public async Task Interface_Should_AnswerAProgramThatSpeaksPlainJson()
    {
        var simulator = await StartAsync();
        var http = Track(new HttpClient { BaseAddress = simulator.Address });
        var call = ModelOf(simulator, ProviderProfile.OpenAi).CompleteAsync(RequestOf("gpt-4o", (ChatRole.User, "first line\nsecond line")), Token);

        // A text is written as the list of its lines, and read as a list or as one string.
        var next = JsonElement.Parse(await http.GetStringAsync("simulator/next?wait=60", Token));

        next.GetProperty("state").GetString().Should().Be("waiting");
        next.GetProperty("messages")[0].GetRawText().Should().Contain("\"first line\"").And.Contain("\"second line\"");
        next.GetProperty("messages")[0].GetProperty("text").GetArrayLength().Should().Be(2);

        using var answered = await http.PostAsync(
            $"simulator/exchanges/{next.GetProperty("id").GetInt64()}/answer",
            new StringContent("""{ "text": "one string\nwith two lines" }""", Encoding.UTF8, "application/json"),
            Token);

        answered.StatusCode.Should().Be(HttpStatusCode.OK);
        answered.Content.Headers.ContentType!.ToString().Should().Be("application/json; charset=utf-8");
        (await call).Content.Should().Be("one string\nwith two lines");

        using var nothing = await http.GetAsync("simulator/next", Token);

        nothing.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await nothing.Content.ReadAsStringAsync(Token)).Should().BeEmpty();
    }

    [Theory]
    [InlineData("GET", "simulator/unknown", 404, "The control interface has no operation GET /simulator/unknown.")]
    [InlineData("DELETE", "simulator/runs", 404, "The control interface has no operation DELETE /simulator/runs.")]
    [InlineData("GET", "simulator/runs/a/b/c", 404, "The control interface has no operation GET /simulator/runs/a/b/c.")]
    [InlineData("GET", "simulator/exchanges/1/answer", 404, "The control interface has no operation GET /simulator/exchanges/1/answer.")]
    [InlineData("GET", "simulator/", 404, "The control interface has no operation GET /simulator/.")]
    [InlineData("GET", "simulator/exchanges/abc", 400, "'abc' is not the number of a request.")]
    [InlineData("GET", "simulator/exchanges/-1", 400, "'-1' is not the number of a request.")]
    [InlineData("GET", "simulator/exchanges/999", 404, "No request has the number 999.")]
    [InlineData("GET", "simulator/next?wait=soon", 400, "The wait is a number of seconds from 0 to 3600.")]
    [InlineData("GET", "simulator/next?wait=-1", 400, "The wait is a number of seconds from 0 to 3600.")]
    [InlineData("GET", "simulator/next?wait=3601", 400, "The wait is a number of seconds from 0 to 3600.")]
    [InlineData("GET", "simulator/next?wait=NaN", 400, "The wait is a number of seconds from 0 to 3600.")]
    [InlineData("GET", "nowhere/v1/chat/completions", 404, "The path '/nowhere/v1/chat/completions' names no provider. The providers are 'openai', 'gapgpt', 'openai-compatible', 'local', 'anthropic', 'google', and the control interface is at '/simulator/'.")]
    [InlineData("GET", "", 404, "The path '/' names no provider.*")]
    [InlineData("GET", "simulator", 404, "The path '/simulator' names no provider.*")]
    public async Task Interface_Should_SayWhatIsWrongWithARequest(string method, string path, int status, string expected)
    {
        var simulator = await StartAsync();
        var http = Track(new HttpClient { BaseAddress = simulator.Address });

        using HttpRequestMessage request = new(new(method), path);
        using var response = await http.SendAsync(request, Token);

        ((int)response.StatusCode).Should().Be(status);
        (await response.Content.ReadFromJsonAsync<JsonElement>(Token)).GetProperty("error").GetString().Should().Match(expected);
    }

    [Theory]
    [InlineData("simulator/runs", "{ broken", "The body cannot be read: *")]
    [InlineData("simulator/runs", "", "The body cannot be read: *")]
    [InlineData("simulator/runs", "null", "The body is empty.")]
    [InlineData("simulator/exchanges/1/answer", """{ "finish": "never" }""", "The body cannot be read: *")]
    [InlineData("simulator/recordings", "{ broken", "The recording cannot be read: *")]
    [InlineData("simulator/recordings?as=bad%20name", """{ "exchanges": [] }""", "The name 'bad name' cannot be used for a run.*")]
    public async Task Interface_Should_RejectABodyThatCannotBeRead(string path, string body, string expected)
    {
        var simulator = await StartAsync();
        var http = Track(new HttpClient { BaseAddress = simulator.Address });

        using var response = await http.PostAsync(path, new StringContent(body, Encoding.UTF8, "application/json"), Token);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadFromJsonAsync<JsonElement>(Token)).GetProperty("error").GetString().Should().Match(expected);
    }

    [Fact]
    public async Task Interface_Should_ExportARunAsTheTextOfARecording()
    {
        var simulator = await StartAsync(Options with { RunName = "scripted", Replay = Recording.OfAnswers(SimulatedAnswer.Of("ok")) });
        var http = Track(new HttpClient { BaseAddress = simulator.Address });

        await ModelOf(simulator, ProviderProfile.OpenAi).CompleteAsync(RequestOf("gpt-4o", (ChatRole.User, "Hi")), Token);

        var text = await http.GetStringAsync("simulator/runs/scripted/recording", Token);
        var actual = Recording.Parse(text);

        text.Should().StartWith("{\n  \"format\": \"mtpr-provider-simulator-recording\",");
        actual.Run.Should().Be("scripted");
        actual.Exchanges.Should().ContainSingle().Which.Should().BeEquivalentTo(new RecordedExchange
        {
            Provider = "openai",
            Model = "gpt-4o",
            Added = [UserMessage("Hi")],
            Answer = SimulatedAnswer.Of("ok"),
        });
    }

    [Theory]
    [InlineData("Origin", "http://example.com", "The provider simulator does not answer the pages of a browser.")]
    [InlineData("Host", "example.com", "The provider simulator is addressed as 127.0.0.1 or as localhost.")]
    public async Task Simulator_Should_RefuseARequestThatAPageInABrowserSends(string header, string value, string expected)
    {
        var simulator = await StartAsync();
        var http = Track(new HttpClient { BaseAddress = simulator.Address });

        foreach (var path in new[] { "simulator/status", "openai/v1/chat/completions" })
        {
            using HttpRequestMessage request = new(HttpMethod.Post, path) { Content = new StringContent("{}") };

            request.Headers.TryAddWithoutValidation(header, value);

            using var response = await http.SendAsync(request, Token);

            response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await response.Content.ReadFromJsonAsync<JsonElement>(Token)).GetProperty("error").GetString().Should().Be(expected);
        }

        (await ClientOf(simulator).RunsAsync(Token)).Should().ContainSingle().Which.Exchanges.Should().Be(0);
    }

    [Fact]
    public async Task Simulator_Should_BeReachedAsLocalhost()
    {
        var simulator = await StartAsync();
        var http = Track(new HttpClient { BaseAddress = new($"http://localhost:{simulator.Address.Port}/") });

        var actual = await http.GetFromJsonAsync<JsonElement>("simulator/status", Token);

        actual.GetProperty("address").GetString().Should().Be($"http://localhost:{simulator.Address.Port}");
    }

    [Fact]
    public async Task Client_Should_SayThatNoSimulatorAnswers()
    {
        var simulator = await StartAsync();
        var client = ClientOf(simulator);

        await simulator.DisposeAsync();

        var actual = () => client.StatusAsync(Token);

        (await actual.Should().ThrowAsync<SimulatorException>().WithMessage($"No simulator answers at {simulator.Address}."))
            .Which.Problem.Should().Be(SimulatorProblem.Unreachable);
    }
}
