using System.Diagnostics;
using System.Text.Json.Nodes;
using MTPR.Agent.Client;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Presentation.Chat;
using MTPR.Agent.Presentation.Services;
using MTPR.Agent.Presentation.Tests.TestDoubles;
using MTPR.Agent.Service;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Presentation.Tests;

/// <summary>
/// A test of what the application shows and does, against a running service on the loopback address. The runs of the service are answered
/// by the models that the test gives it. The test runs as the user interface does: on one thread, to which everything comes back.
/// </summary>
public abstract class PresentationTest : IntegrationTest, IAsyncLifetime
{
    protected const string Answer = "The sample greets people.";

    protected static readonly TimeSpan LongestWait = TimeSpan.FromMinutes(2);

    protected static readonly string ReadReadme = ScriptedModel.ToolCall("read_file", """{"path":"README.md"}""");

    private readonly List<ServiceHost> hosts = [];
    private readonly List<AgentServiceClient> clients = [];

    protected PresentationTest()
    {
        Root = Path.Combine(Path.GetTempPath(), "mtpr-presentation-" + Guid.NewGuid().ToString("N"));
        Workspace = Path.Combine(Root, "workspace");
        Directory.CreateDirectory(Workspace);
        File.WriteAllText(Path.Combine(Workspace, "README.md"), "# Sample\nThe sample greets people.\n");
        SettingsFile = Path.Combine(Root, "agent.json");
        File.WriteAllText(SettingsFile, """{ "model": "scripted", "maxIterations": 5, "permissions": { "mode": "readOnly", "rules": [] } }""");
    }

    protected string Root { get; }

    protected string Workspace { get; }

    protected string SettingsFile { get; }

    protected Queue<ILanguageModel> Models { get; } = new();

    protected ServiceHost Host { get; private set; } = null!;

    /// <summary>
    /// Gets a client of the service that is not the application, such as the console client.
    /// </summary>
    protected AgentServiceClient Other { get; private set; } = null!;

    /// <summary>
    /// Gets the messages of the requests that did not reach the service.
    /// </summary>
    protected List<string> Unreachable { get; } = [];

    protected static CancellationToken Token => TestContext.Current.CancellationToken;

    public virtual async ValueTask InitializeAsync()
    {
        Host = await StartAsync(OptionsOf());
        Other = ClientOf(Host, "console");
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var client in clients)
        {
            client.Dispose();
        }

        foreach (var host in hosts)
        {
            await host.DisposeAsync();
        }

        TestDirectory.Delete(Root);
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Runs a test as the user interface runs its code.
    /// </summary>
    protected static Task Ui(Func<Task> test) => UiThread.RunAsync(test);

    /// <summary>
    /// Waits until the application shows what the test expects.
    /// </summary>
    protected static async Task UntilAsync(Func<bool> shown, string what)
    {
        var waited = Stopwatch.StartNew();

        while (!shown())
        {
            if (waited.Elapsed > LongestWait)
            {
                throw new TimeoutException($"The application did not show in time: {what}.");
            }

            await Task.Delay(TimeSpan.FromMilliseconds(10), Token);
        }
    }

    protected ServiceOptions OptionsOf(string data = "data") =>
        new()
        {
            SettingsFiles = [SettingsFile],
            DataDirectory = Path.Combine(Root, data),
            Address = new("http://127.0.0.1:9/gapgpt/v1/"),
            Models = () => Models.Dequeue(),
        };

    protected async Task<ServiceHost> StartAsync(ServiceOptions options)
    {
        var host = await ServiceHost.StartAsync(options, Token);

        hosts.Add(host);

        return host;
    }

    /// <summary>
    /// Creates a client of a service, which gives up quickly when the service is gone.
    /// </summary>
    /// <param name="host">The service.</param>
    /// <param name="name">The name of the client.</param>
    /// <param name="line">The line to the service, when the test holds requests on it or cuts it.</param>
    protected AgentServiceClient ClientOf(ServiceHost host, string name = "desktop", LineHandler? line = null)
    {
        AgentServiceClient client = new(host.Handshake, name, line) { ReconnectAttempts = 1, ReconnectDelay = TimeSpan.FromMilliseconds(10) };

        clients.Add(client);

        return client;
    }

    /// <summary>
    /// Creates a client whose requests never reach a service.
    /// </summary>
    /// <param name="patient">
    /// Whether the client waits long before it tries to follow the events again, so that a test can send requests in a session
    /// before the client gives up on its events.
    /// </param>
    /// <param name="handler">What fails the requests; a network that cannot reach the service when omitted.</param>
    protected AgentServiceClient UnreachableClient(bool patient = false, HttpMessageHandler? handler = null)
    {
        AgentServiceClient client = new(new(ServiceProtocol.Version, new("http://127.0.0.1:9/"), "the-secret"), "desktop", handler ?? new UnreachableHandler())
        {
            ReconnectAttempts = 1,
            ReconnectDelay = patient ? LongestWait : TimeSpan.FromMilliseconds(10),
        };

        clients.Add(client);

        return client;
    }

    /// <summary>
    /// Follows the events of a session with the other client until one of them is what the test waits for, however much of it the application
    /// has read by then.
    /// </summary>
    protected async Task<ServiceEvent> EventAsync(string session, Predicate<ServiceEvent> awaited)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(Token);

        limit.CancelAfter(LongestWait);

        await foreach (var happened in Other.FollowAsync(session, 0, limit.Token))
        {
            if (awaited(happened))
            {
                return happened;
            }
        }

        throw new InvalidOperationException("The events ended before the one that the test waits for.");
    }

    /// <summary>
    /// Follows the events of a session with the other client until a run ended.
    /// </summary>
    /// <param name="session">The session.</param>
    /// <param name="run">The run; the first one that ended when omitted.</param>
    protected async Task<ResultInfo> EndOfRunAsync(string session, string? run = null) =>
        (await EventAsync(session, happened => happened.Result is not null && (run is null || happened.Run == run))).Result!;

    /// <summary>
    /// Creates the connection of the application to a service of the test.
    /// </summary>
    /// <param name="host">The service.</param>
    /// <param name="started">Whether the application counts as the one that started the service.</param>
    /// <param name="ended">Completed by the test when the service ended.</param>
    /// <param name="stopped">Receives a word when the application stops the service.</param>
    /// <param name="line">The line to the service, when the test holds requests on it or cuts it.</param>
    /// <param name="stopping">Completed by the test when the service that the application stops has stopped; it stops at once when omitted.</param>
    protected ServiceConnection ConnectionTo(
        ServiceHost host,
        bool started = true,
        TaskCompletionSource? ended = null,
        List<string>? stopped = null,
        LineHandler? line = null,
        TaskCompletionSource? stopping = null) =>
        new(
            ClientOf(host, line: line),
            started,
            (ended ?? new()).Task,
            async () =>
            {
                stopped?.Add("stopped");
                await (stopping?.Task ?? Task.CompletedTask);
            });

    /// <summary>
    /// Changes the settings of the runs so that the agent asks before it reads a file.
    /// </summary>
    protected Task AskBeforeReadingAsync() =>
        Other.ChangeSettingsAsync(
            JsonNode.Parse("""{ "permissions": { "mode": "readOnly", "rules": [{ "tool": "read_file", "decision": "ask" }] } }""")!.AsObject(),
            Token);

    /// <summary>
    /// Creates the chat of a client, which keeps the messages of the requests that did not reach the service.
    /// </summary>
    protected ChatViewModel ChatOf(AgentServiceClient client) => new(client, new(), Unreachable.Add);
}
