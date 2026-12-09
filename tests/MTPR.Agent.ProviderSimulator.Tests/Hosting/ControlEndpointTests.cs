using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using MTPR.Agent.ProviderSimulator.Hosting;
using MTPR.Agent.ProviderSimulator.Store;
using Mtpr.TestUtilities;

namespace MTPR.Agent.ProviderSimulator.Tests.Hosting;

/// <summary>
/// The control interface without a network, for what depends on the moment at which a request is being served.
/// </summary>
public sealed class ControlEndpointTests : UnitTest, IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "mtpr-control-" + Guid.NewGuid().ToString("N"));
    private readonly CancellationTokenSource stopping = new();
    private readonly ExchangeStore store;
    private readonly ControlEndpoint endpoint;

    public ControlEndpointTests()
    {
        store = new(Path.Combine(root, "simulator.db"));
        endpoint = new(new(store, new() { RunName = "run" }), stopping.Token);
    }

    public void Dispose()
    {
        store.Dispose();
        stopping.Dispose();
        Directory.Delete(root, recursive: true);
    }

    [Fact]
    public async Task Next_Should_TellAResponderThatTheSimulatorStops()
    {
        var context = contextOf("?wait=600");
        var waiting = endpoint.HandleAsync(context, "next");

        waiting.IsCompleted.Should().BeFalse();
        await stopping.CancelAsync();
        await waiting;

        context.Response.StatusCode.Should().Be(503);
        bodyOf(context).GetProperty("error").GetString().Should().Be("The provider simulator stops.");
    }

    [Fact]
    public async Task Next_Should_End_When_TheResponderGoesAway()
    {
        using CancellationTokenSource gone = new();
        var context = contextOf("?wait=600");

        context.RequestAborted = gone.Token;

        var waiting = endpoint.HandleAsync(context, "next");

        waiting.IsCompleted.Should().BeFalse();
        await gone.CancelAsync();
        await waiting;

        stopping.IsCancellationRequested.Should().BeFalse();
    }

    [Fact]
    public async Task Next_Should_AnswerAtOnce_When_TheResponderDoesNotWait()
    {
        var context = contextOf(string.Empty);

        await endpoint.HandleAsync(context, "next");

        context.Response.StatusCode.Should().Be(204);
        context.Response.Body.Length.Should().Be(0);
    }

    private static DefaultHttpContext contextOf(string query)
    {
        DefaultHttpContext context = new();

        context.Request.Method = "GET";
        context.Request.QueryString = new(query);
        context.Response.Body = new MemoryStream();

        return context;
    }

    private static JsonElement bodyOf(DefaultHttpContext context) =>
        JsonElement.Parse(Encoding.UTF8.GetString(((MemoryStream)context.Response.Body).ToArray()));
}
