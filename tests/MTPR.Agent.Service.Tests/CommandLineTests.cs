using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using MTPR.Agent.Client;
using MTPR.Agent.Service.CommandLine;
using MTPR.Agent.Service.Tests.TestDoubles;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Service.Tests;

public sealed class CommandLineTests : IntegrationTest, IDisposable
{
    private const string key = "sk-the-key-of-the-service";

    private static readonly TimeSpan longestStart = TimeSpan.FromMinutes(1);

    private readonly string root = Path.Combine(Path.GetTempPath(), "mtpr-service-cli-" + Guid.NewGuid().ToString("N"));
    private readonly StringWriter error = new();

    public CommandLineTests()
    {
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, "agent.json"), """{ "model": "scripted" }""");
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private string EndpointFile => Path.Combine(root, "endpoint.json");

    public void Dispose()
    {
        error.Dispose();
        TestDirectory.Delete(root);
    }

    [Fact]
    public async Task Help_Should_ShowTheOptions()
    {
        using StringWriter output = new();

        var exitCode = await ServiceCommandLine.RunAsync(["--help"], output, error, environment(), Token);

        exitCode.Should().Be(ServiceCommandLine.Succeeded);
        output.ToString().Should().StartWith("Usage: MTPR.Agent.Service [options]").And.Contain("--approval-timeout <seconds>");
        error.ToString().Should().BeEmpty();
    }

    [Theory]
    [InlineData(new[] { "--port" }, "The option --port needs a value.")]
    [InlineData(new[] { "--colour", "red" }, "The option --colour is not known.")]
    [InlineData(new[] { "--port", "1", "--port", "2" }, "The option --port is given twice.")]
    [InlineData(new[] { "--provider", "mistral" }, "The provider 'mistral' is not known. The providers are gapgpt, openai, openai-compatible, local, anthropic, google.")]
    [InlineData(new[] { "--port", "70000" }, "The port '70000' is no number from 0 to 65535.")]
    [InlineData(new[] { "--port", "-1" }, "The port '-1' is no number from 0 to 65535.")]
    [InlineData(new[] { "--timeout", "0" }, "The option --timeout takes a number of seconds above 0, not '0'.")]
    [InlineData(new[] { "--approval-timeout", "soon" }, "The option --approval-timeout takes a number of seconds above 0, not 'soon'.")]
    [InlineData(new[] { "--address", "ftp://example.com" }, "The address 'ftp://example.com' is no address of a service on HTTP or HTTPS.")]
    [InlineData(new[] { "--address", "no address" }, "The address 'no address' is no address of a service on HTTP or HTTPS.")]
    [InlineData(new[] { "--key-variable", "MISSING_KEY" }, "The environment variable 'MISSING_KEY' does not hold a key that the agent would keep to itself: *")]
    [InlineData(new[] { "--key-variable", "SHORT_KEY" }, "The environment variable 'SHORT_KEY' does not hold a key *")]
    [InlineData(new[] { "--key-variable", "COLOUR" }, "The environment variable 'COLOUR' does not hold a key *")]
    [InlineData(new[] { "--client-process", "the-desktop" }, "The process 'the-desktop' of the client is no identifier of a process.")]
    [InlineData(new[] { "--client-process", "0" }, "The process '0' of the client is no identifier of a process.")]
    public async Task Service_Should_RefuseOptionsThatItCannotUnderstand(string[] arguments, string message)
    {
        using StringWriter output = new();

        var exitCode = await ServiceCommandLine.RunAsync(arguments, output, error, environment(), Token);

        exitCode.Should().Be(ServiceCommandLine.Misused);
        output.ToString().Should().BeEmpty();
        error.ToString().ReplaceLineEndings("\n").Split('\n')[0].Should().Match(message);
        error.ToString().Should().Contain("Usage: MTPR.Agent.Service [options]");
    }

    [Fact]
    public async Task Service_Should_RefuseASettingsFileThatDoesNotExist()
    {
        using StringWriter output = new();

        var exitCode = await ServiceCommandLine.RunAsync(["--settings", "missing.json"], output, error, environment(), Token);

        exitCode.Should().Be(ServiceCommandLine.Misused);
        error.ToString().Should().StartWith($"The configuration file '{Path.Combine(root, "missing.json")}' does not exist.");
    }

    [Fact]
    public async Task Service_Should_RunWithItsOptions_UntilAClientAsksItToStop()
    {
        using LineWriter output = new();
        var endpoint = Path.Combine(root, "endpoint", "service.json");
        string[] arguments =
        [
            "--settings", "agent.json",
            "--data", "service-data",
            "--provider", "openai",
            "--address", "http://127.0.0.1:9/v1",
            "--key-variable", "SERVICE_API_KEY",
            "--timeout", "30",
            "--approval-timeout", "none",
            "--endpoint-file", endpoint,
        ];

        var running = ServiceCommandLine.RunAsync(arguments, output, error, environment(), Token);
        var handshake = ServiceHandshake.Parse(await output.FirstLine.WaitAsync(longestStart, Token));

        using (AgentServiceClient client = new(handshake, "tests"))
        {
            var service = await client.GetServiceAsync(Token);

            service.Provider.Should().Be("openai");
            service.Address.Should().Be("http://127.0.0.1:9/v1/");
            service.KeySet.Should().BeTrue();
            service.Model.Should().Be("scripted");
            service.ApprovalTimeoutSeconds.Should().BeNull();
            (await client.GetSettingsAsync(Token)).Files.Should().Equal(Path.Combine(root, "agent.json"));
            Client.EndpointFile.Read(endpoint).Should().Be(handshake);
            Directory.Exists(Path.Combine(root, "service-data")).Should().BeTrue();

            await client.StopServiceAsync(Token);
        }

        (await running.WaitAsync(longestStart, Token)).Should().Be(ServiceCommandLine.Succeeded);
        File.Exists(endpoint).Should().BeFalse();
        error.ToString().Should().BeEmpty();
    }

    [Fact]
    public async Task Service_Should_RunWithTheDefaults_UntilTheProcessIsAskedToStop()
    {
        using LineWriter output = new();
        using CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(Token);

        var running = ServiceCommandLine.RunAsync([], output, error, environment(), stop.Token);
        var handshake = ServiceHandshake.Parse(await output.FirstLine.WaitAsync(longestStart, Token));

        using (AgentServiceClient client = new(handshake, "tests"))
        {
            var service = await client.GetServiceAsync(Token);

            service.Provider.Should().Be("gapgpt");
            service.Address.Should().Be("https://api.gapgpt.app/v1/");
            service.KeySet.Should().BeFalse();
            service.ApprovalTimeoutSeconds.Should().Be(600);

            // Without a settings file the settings name no model, and the service says why no run can start.
            service.Model.Should().BeNull();
            (await client.GetSettingsAsync(Token)).Problem.Should().Contain("The setting 'model' is missing.");
        }

        Client.EndpointFile.Read(EndpointFile).Should().Be(handshake);
        Directory.Exists(Path.Combine(root, "data")).Should().BeTrue();

        await stop.CancelAsync();

        (await running.WaitAsync(longestStart, Token)).Should().Be(ServiceCommandLine.Succeeded);
        File.Exists(EndpointFile).Should().BeFalse();
    }

    [Fact]
    public async Task Service_Should_Stop_WhenTheProcessOfItsClientEnds()
    {
        using LineWriter output = new();

        // A program that waits for its input stands in for the client that started the service.
        using var client = Process.Start(new ProcessStartInfo(OperatingSystem.IsWindows() ? "cmd.exe" : "cat")
        {
            Arguments = OperatingSystem.IsWindows() ? "/c \"set /p line=\"" : string.Empty,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        })!;

        var id = client.Id.ToString(CultureInfo.InvariantCulture);
        var running = ServiceCommandLine.RunAsync(["--endpoint-file", "none", "--client-process", id], output, error, environment(), Token);
        var handshake = ServiceHandshake.Parse(await output.FirstLine.WaitAsync(longestStart, Token));

        using (AgentServiceClient serviceClient = new(handshake, "tests"))
        {
            (await serviceClient.GetServiceAsync(Token)).Sessions.Should().Be(0);
        }

        running.IsCompleted.Should().BeFalse();

        // The client ends without asking the service to stop, as an application does that is ended from outside.
        client.Kill(entireProcessTree: true);

        (await running.WaitAsync(longestStart, Token)).Should().Be(ServiceCommandLine.Succeeded);
        error.ToString().Should().BeEmpty();
    }

    [Fact]
    public async Task Service_Should_StopAtOnce_WhenTheProcessOfItsClientIsGoneAlready()
    {
        using LineWriter output = new();

        // No process has this identifier on any system.
        var gone = int.MaxValue.ToString(CultureInfo.InvariantCulture);

        var exitCode = await ServiceCommandLine.RunAsync(["--endpoint-file", "none", "--client-process", gone], output, error, environment(), Token)
            .WaitAsync(longestStart, Token);

        exitCode.Should().Be(ServiceCommandLine.Succeeded);
        ServiceHandshake.Parse(await output.FirstLine.WaitAsync(longestStart, Token)).Protocol.Should().Be(ServiceProtocol.Version);
    }

    [Fact]
    public async Task Service_Should_LeaveNoEndpointFile_WhenItIsToldSo()
    {
        using LineWriter output = new();

        var running = ServiceCommandLine.RunAsync(["--endpoint-file", "none"], output, error, environment(), Token);
        var handshake = ServiceHandshake.Parse(await output.FirstLine.WaitAsync(longestStart, Token));

        File.Exists(EndpointFile).Should().BeFalse();

        using (AgentServiceClient client = new(handshake, "tests"))
        {
            await client.StopServiceAsync(Token);
        }

        (await running.WaitAsync(longestStart, Token)).Should().Be(ServiceCommandLine.Succeeded);
    }

    [Fact]
    public async Task Service_Should_Fail_WhenItCannotListen()
    {
        using LineWriter output = new();
        TcpListener occupied = new(IPAddress.Loopback, 0);

        occupied.Start();

        try
        {
            var port = ((IPEndPoint)occupied.LocalEndpoint).Port.ToString(CultureInfo.InvariantCulture);

            var exitCode = await ServiceCommandLine.RunAsync(["--port", port], output, error, environment(), Token);

            exitCode.Should().Be(ServiceCommandLine.Failed);
            error.ToString().Should().StartWith($"The agent service cannot listen on the port {port}.");
            output.ToString().Should().BeEmpty();
        }
        finally
        {
            occupied.Stop();
            occupied.Dispose();
        }
    }

    [Fact]
    public async Task Service_Should_StopWaiting_WhenTheProcessIsAskedToStopBeforeAnotherServiceIsDoneWithTheDataDirectory()
    {
        using LineWriter output = new();
        using CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(Token);

        await using var other = await ServiceHost.StartAsync(new() { DataDirectory = Path.Combine(root, "data") }, Token);

        var waiting = ServiceCommandLine.RunAsync([], output, error, environment(), stop.Token);

        waiting.IsCompleted.Should().BeFalse();

        await stop.CancelAsync();

        (await waiting.WaitAsync(longestStart, Token)).Should().Be(ServiceCommandLine.Succeeded);
        output.ToString().Should().BeEmpty();
        error.ToString().Should().BeEmpty();
    }

    [Fact]
    public async Task Program_Should_ShowTheOptions()
    {
        (await Program.Main(["--help"])).Should().Be(ServiceCommandLine.Succeeded);
    }

    [Fact]
    public void StopSignal_Should_CancelItsToken_AndKeepTheProcessRunningUntilTheServiceStopped()
    {
        using StopSignal stop = new();
        PosixSignalContext context = new(PosixSignal.SIGTERM);

        stop.Token.IsCancellationRequested.Should().BeFalse();

        stop.Handle(context);

        context.Cancel.Should().BeTrue();
        stop.Token.IsCancellationRequested.Should().BeTrue();
    }

    [Fact]
    public void Environment_Should_BeTheOneOfTheProcess()
    {
        var actual = ServiceEnvironment.OfProcess();

        actual.CurrentDirectory.Should().Be(Environment.CurrentDirectory);
        actual.EndpointFile.Should().Be(Client.EndpointFile.DefaultPath);
        actual.DataDirectory.Should().Be(Path.GetDirectoryName(Client.EndpointFile.DefaultPath));
        actual.Variables.Should().ContainKey(Environment.GetEnvironmentVariables().Keys.Cast<string>().First());
        actual.TimeProvider.Should().BeSameAs(TimeProvider.System);
    }

    private ServiceEnvironment environment() =>
        new(
            root,
            Path.Combine(root, "data"),
            EndpointFile,
            new Dictionary<string, string>
            {
                ["SERVICE_API_KEY"] = key,
                ["SHORT_KEY"] = "abc",
                ["COLOUR"] = "a-long-value-of-a-colour",
            },
            TimeProvider.System);
}
