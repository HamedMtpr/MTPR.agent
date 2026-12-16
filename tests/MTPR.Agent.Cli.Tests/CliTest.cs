using System.Text.Json.Nodes;
using MTPR.Agent.Cli.CommandLine;
using MTPR.Agent.Cli.Tests.TestDoubles;
using MTPR.Agent.Client;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Service;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Cli.Tests;

/// <summary>
/// A test of the console client against a running service, which left its handshake in an endpoint file. The current directory of the client
/// is the workspace of the test, and the runs of the service are answered by the models that the test gives it.
/// </summary>
public abstract class CliTest : IntegrationTest, IAsyncLifetime
{
    protected const string Answer = "The sample greets people.";

    protected static readonly TimeSpan LongestRun = TimeSpan.FromMinutes(2);

    protected static readonly string ReadReadme = ScriptedModel.ToolCall("read_file", """{"path":"README.md"}""");

    private readonly List<ServiceHost> hosts = [];
    private readonly List<AgentServiceClient> clients = [];

    protected CliTest()
    {
        Root = Path.Combine(Path.GetTempPath(), "mtpr-cli-" + Guid.NewGuid().ToString("N"));
        Workspace = Path.Combine(Root, "workspace");
        Directory.CreateDirectory(Workspace);
        File.WriteAllText(Path.Combine(Workspace, "README.md"), "# Sample\nThe sample greets people.\n");
        SettingsFile = Path.Combine(Root, "agent.json");
        File.WriteAllText(SettingsFile, """{ "model": "scripted", "maxIterations": 5, "permissions": { "mode": "readOnly", "rules": [] } }""");
    }

    protected string Root { get; }

    protected string Workspace { get; }

    protected string SettingsFile { get; }

    protected string EndpointFile => Path.Combine(Root, "endpoint.json");

    protected Queue<ILanguageModel> Models { get; } = new();

    protected ServiceHost Host { get; private set; } = null!;

    /// <summary>
    /// Gets a client of the service that is not the console client, such as a desktop application.
    /// </summary>
    protected AgentServiceClient Other { get; private set; } = null!;

    protected static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        Host = await StartAsync(OptionsOf() with { EndpointFile = EndpointFile });
        Other = ClientOf(Host);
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

    protected AgentServiceClient ClientOf(ServiceHost host, string name = "desktop")
    {
        AgentServiceClient client = new(host.Handshake, name);

        clients.Add(client);

        return client;
    }

    /// <summary>
    /// Changes the settings of the runs so that the agent asks before it reads a file.
    /// </summary>
    protected Task AskBeforeReadingAsync() =>
        Other.ChangeSettingsAsync(
            JsonNode.Parse("""{ "permissions": { "mode": "readOnly", "rules": [{ "tool": "read_file", "decision": "ask" }] } }""")!.AsObject(),
            Token);

    /// <summary>
    /// Runs a command of the console client.
    /// </summary>
    protected async Task<Outcome> CliAsync(string[] arguments, string input = "", TextWriter? output = null, CancellationTokenSource? stop = null)
    {
        using StringReader reader = new(input);
        using StringWriter error = new();
        var written = output ?? new StringWriter();

        try
        {
            var exitCode = await CliCommandLine.RunAsync(arguments, reader, written, error, new(Workspace, EndpointFile), stop?.Token ?? CancellationToken.None)
                .WaitAsync(LongestRun, Token);

            return new(exitCode, written.ToString() ?? string.Empty, error.ToString());
        }
        finally
        {
            if (output is null)
            {
                await written.DisposeAsync();
            }
        }
    }

    /// <summary>
    /// What a command of the console client did.
    /// </summary>
    protected sealed record Outcome(int ExitCode, string Output, string Error);
}
