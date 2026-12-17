using System.Net;
using System.Text.Json;
using MTPR.Agent.Client;
using MTPR.Agent.Service.Tests.TestDoubles;

namespace MTPR.Agent.Service.Tests;

public sealed class EventStreamTests : ServiceTest
{
    [Fact]
    public async Task Events_Should_ComeAsServerSentEvents_WithTheirNumberAndType()
    {
        var (session, last) = await finishedRunAsync();

        using var http = RawClient();
        using var response = await http.GetAsync($"v1/sessions/{session}/events?after={last - 1}", HttpCompletionOption.ResponseHeadersRead, Token);
        var lines = await firstEventAsync(response);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.Should().Be(ServiceProtocol.EventStream);
        response.Headers.CacheControl!.NoCache.Should().BeTrue();
        lines[0].Should().Be($"id: {last}");
        lines[1].Should().Be("event: run.ended");
        lines[2].Should().StartWith("data: ");

        // The data holds the fields of its type, with names in camel case, and leaves out the fields of the other types.
        using var data = JsonDocument.Parse(lines[2]["data: ".Length..]);
        var names = data.RootElement.EnumerateObject().Select(property => property.Name);

        names.Should().Equal("sequence", "type", "time", "run", "result");
        data.RootElement.GetProperty("result").GetProperty("status").GetString().Should().Be("succeeded");
    }

    [Fact]
    public async Task Events_Should_GoOnAfterTheLastEventThatTheClientNames()
    {
        var (session, last) = await finishedRunAsync();

        using var http = RawClient();
        using HttpRequestMessage request = new(HttpMethod.Get, $"v1/sessions/{session}/events?after=1");

        // The header of the standard and the query can both name the last event; the later one counts.
        request.Headers.Add("Last-Event-ID", (last - 1).ToString(System.Globalization.CultureInfo.InvariantCulture));

        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, Token);

        (await firstEventAsync(response))[0].Should().Be($"id: {last}");
        (await EventsUntilEndAsync(session, last - 2)).Select(happened => happened.Sequence).Should().Equal(last - 1, last);
    }

    [Theory]
    [InlineData("?after=x", null)]
    [InlineData("?after=-1", null)]
    [InlineData("", "1.5")]
    public async Task Events_Should_RefuseANumberThatNamesNoEvent(string query, string? header)
    {
        var session = await OpenAsync();

        using var http = RawClient();
        using HttpRequestMessage request = new(HttpMethod.Get, $"v1/sessions/{session.Id}/events{query}");

        if (header is not null)
        {
            request.Headers.Add("Last-Event-ID", header);
        }

        using var response = await http.SendAsync(request, Token);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync(Token)).Should().Contain("The number of an event is a whole number from 0.");
    }

    [Fact]
    public async Task Events_Should_End_WhenTheClientGoesAway()
    {
        Models.Enqueue(new ScriptedModel(ScriptedModel.Forever));

        var session = await OpenAsync();

        await Client.StartRunAsync(session.Id, TaskRequest.Coding("What does the sample do?"), Token);

        using (var http = RawClient())
        {
            using var response = await http.GetAsync($"v1/sessions/{session.Id}/events", HttpCompletionOption.ResponseHeadersRead, Token);

            (await firstEventAsync(response))[1].Should().Be("event: run.started");
        }

        // The service keeps serving after the client that went away: the session runs on, and its run can be stopped.
        var stopped = await Client.StopRunAsync(session.Id, "run-1", Token);

        stopped.Id.Should().Be("run-1");
        (await EventsUntilEndAsync(session.Id))[^1].Result!.Status.Should().Be("cancelled");
    }

    [Fact]
    public async Task Follow_Should_ConnectAgain_AfterTheConnectionBroke_AndMissNoEvent()
    {
        Models.Enqueue(new ScriptedModel(ScriptedModel.Forever));

        var session = await OpenAsync();

        await Client.StartRunAsync(session.Id, TaskRequest.Coding("What does the sample do?"), Token);
        await FirstAsync(session.Id, happened => happened.Kind == "modelRequested");

        BreakingHandler handler = new();
        var breaking = ClientOf(Host, "breaking", handler);
        var following = EventsUntilEndAsync(session.Id, client: breaking);

        while (handler.Connections < 2)
        {
            await Task.Delay(20, Token);
        }

        await Client.StopRunAsync(session.Id, "run-1", Token);

        var events = await following.WaitAsync(LongestRun, Token);

        events.Select(happened => happened.Sequence).Should().Equal(Enumerable.Range(1, events.Count).Select(number => (long)number));
        events[^1].Result!.Status.Should().Be("cancelled");
        handler.Connections.Should().Be(2);
    }

    /// <returns>A session whose run ended, and the number of its last event.</returns>
    private async Task<(string Session, long Last)> finishedRunAsync()
    {
        Models.Enqueue(new ScriptedModel(Answer));

        var session = await OpenAsync();

        await Client.StartRunAsync(session.Id, TaskRequest.Coding("What does the sample do?"), Token);

        return (session.Id, (await EventsUntilEndAsync(session.Id))[^1].Sequence);
    }

    /// <returns>The lines of the first event of a stream.</returns>
    private static async Task<List<string>> firstEventAsync(HttpResponseMessage response)
    {
        using var reader = new StreamReader(await response.Content.ReadAsStreamAsync(Token));
        List<string> lines = [];

        while (await reader.ReadLineAsync(Token) is { Length: > 0 } line)
        {
            lines.Add(line);
        }

        return lines;
    }
}
