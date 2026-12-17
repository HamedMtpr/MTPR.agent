using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Nodes;
using MTPR.Agent.Client;
using MTPR.Agent.Core.Abstractions;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Service.Tests;

/// <summary>
/// A test with a running service on the loopback address, a workspace and a data directory, which it stops and deletes at its end.
/// The runs of the service are answered by the models that the test gives it, in their order.
/// </summary>
public abstract class ServiceTest : IntegrationTest, IAsyncLifetime
{
    protected const string Answer = "The sample greets people.";

    protected static readonly TimeSpan LongestRun = TimeSpan.FromMinutes(2);

    private readonly List<ServiceHost> hosts = [];
    private readonly List<AgentServiceClient> clients = [];

    protected ServiceTest()
    {
        Root = Path.Combine(Path.GetTempPath(), "mtpr-service-" + Guid.NewGuid().ToString("N"));
        Workspace = Path.Combine(Root, "workspace");
        Directory.CreateDirectory(Workspace);
        File.WriteAllText(Path.Combine(Workspace, "README.md"), "# Sample\nThe sample greets people.\n");
        SettingsFile = Path.Combine(Root, "agent.json");
        File.WriteAllText(SettingsFile, """{ "model": "scripted", "maxIterations": 5, "permissions": { "mode": "readOnly", "rules": [] } }""");
    }

    protected string Root { get; }

    protected string Workspace { get; }

    protected string DataDirectory => Path.Combine(Root, "data");

    protected string SettingsFile { get; }

    protected Queue<ILanguageModel> Models { get; } = new();

    protected ServiceHost Host { get; private set; } = null!;

    protected AgentServiceClient Client { get; private set; } = null!;

    protected static CancellationToken Token => TestContext.Current.CancellationToken;

    public virtual async ValueTask InitializeAsync()
    {
        Host = await StartAsync(OptionsOf());
        Client = ClientOf(Host);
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
    /// Gets the options of a service with the settings of the test, whose runs the models of the test answer.
    /// </summary>
    /// <param name="data">The name of the data directory under the root of the test.</param>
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
    /// Creates a client of a service, which the test disposes at its end.
    /// </summary>
    protected AgentServiceClient ClientOf(ServiceHost host, string name = "tests", HttpMessageHandler? handler = null)
    {
        AgentServiceClient client = new(host.Handshake, name, handler)
        {
            ReconnectAttempts = 2,
            ReconnectDelay = TimeSpan.FromMilliseconds(50),
        };

        clients.Add(client);

        return client;
    }

    protected HttpClient RawClient(ServiceHandshake? handshake = null, bool authorized = true)
    {
        var used = handshake ?? Host.Handshake;
        HttpClient http = new() { BaseAddress = used.Address };

        if (authorized)
        {
            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", used.Secret);
        }

        return http;
    }

    protected Task<SessionInfo> OpenAsync(string? checkpoints = null) => Client.OpenSessionAsync(new(Workspace, Checkpoints: checkpoints), Token);

    /// <summary>
    /// Changes the settings of the runs so that the agent asks before it reads a file.
    /// </summary>
    protected static Task<SettingsInfo> AskBeforeReadingAsync(AgentServiceClient client) =>
        client.ChangeSettingsAsync(
            JsonNode.Parse("""{ "permissions": { "mode": "readOnly", "rules": [{ "tool": "read_file", "decision": "ask" }] } }""")!.AsObject(),
            Token);

    /// <summary>
    /// Follows the events of a session until a run ended.
    /// </summary>
    protected async Task<List<ServiceEvent>> EventsUntilEndAsync(string session, long after = 0, AgentServiceClient? client = null)
    {
        List<ServiceEvent> events = [];
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(Token);

        limit.CancelAfter(LongestRun);

        await foreach (var happened in (client ?? Client).FollowAsync(session, after, limit.Token))
        {
            events.Add(happened);

            if (happened.Type == ServiceEventTypes.RunEnded)
            {
                break;
            }
        }

        return events;
    }

    /// <summary>
    /// Follows the events of a session until one comes that matches.
    /// </summary>
    protected async Task<ServiceEvent> FirstAsync(string session, Func<ServiceEvent, bool> match, AgentServiceClient? client = null)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(Token);

        limit.CancelAfter(LongestRun);

        await foreach (var happened in (client ?? Client).FollowAsync(session, 0, limit.Token))
        {
            if (match(happened))
            {
                return happened;
            }
        }

        throw new InvalidOperationException("The events ended before one that matches.");
    }

    protected Task<ServiceEvent> FirstAsync(string session, string type, AgentServiceClient? client = null) =>
        FirstAsync(session, happened => happened.Type == type, client);

    protected List<JsonElement> AuditEntries(string? dataDirectory = null) =>
        [.. Directory.EnumerateFiles(Path.Combine(dataDirectory ?? DataDirectory, "audit"), "audit-*.jsonl")
            .Order(StringComparer.Ordinal)
            .SelectMany(File.ReadLines)
            .Select(line => JsonElement.Parse(line))];
}
