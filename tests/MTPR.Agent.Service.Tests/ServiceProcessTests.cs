using System.ComponentModel;
using System.Diagnostics;
using MTPR.Agent.Client;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Service.Tests;

/// <summary>
/// A client starts the service as a process of its own, as the desktop application does: it reads the handshake of the service
/// from its output, drives it over the protocol, and stops it when it is done.
/// </summary>
public sealed class ServiceProcessTests : IntegrationTest, IDisposable
{
    private static readonly string library = Path.Combine(AppContext.BaseDirectory, "MTPR.Agent.Service.dll");
    private static readonly string program = Path.Combine(AppContext.BaseDirectory, OperatingSystem.IsWindows() ? "MTPR.Agent.Service.exe" : "MTPR.Agent.Service");

    private readonly string root = Path.Combine(Path.GetTempPath(), "mtpr-process-" + Guid.NewGuid().ToString("N"));

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        if (Directory.Exists(root))
        {
            TestDirectory.Delete(root);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task StartAsync_Should_StartTheService_ReadItsHandshake_AndStopIt(bool asLibrary)
    {
        // A library is started with dotnet, and the program of the service by itself.
        var options = ServiceProcessOptions.For(asLibrary ? library : program, optionsOf()) with { ClientName = "tests" };

        var service = await AgentServiceProcess.StartAsync(options, Token);

        options.FileName.Should().Be(asLibrary ? "dotnet" : program);
        service.Id.Should().BePositive();
        service.Handshake.Protocol.Should().Be(ServiceProtocol.Version);

        using (AgentServiceClient client = new(service.Handshake, "tests"))
        {
            var info = await client.GetServiceAsync(Token);

            info.KeySet.Should().BeFalse();
            info.Sessions.Should().Be(0);
        }

        service.Exited.IsCompleted.Should().BeFalse();

        await service.DisposeAsync();

        // The service was asked to stop and ended by itself. A second stop changes nothing.
        (await service.Exited).Should().Be(0);
        await service.DisposeAsync();
        File.Exists(Path.Combine(root, "data", "defaults.json")).Should().BeTrue();
    }

    [Fact]
    public async Task StartAsync_Should_GiveTheServiceTheVariablesOfItsOptions()
    {
        var options = ServiceProcessOptions.For(library, [.. optionsOf(), "--key-variable", "MTPR_TEST_SERVICE_KEY"]) with
        {
            Environment = new Dictionary<string, string> { ["MTPR_TEST_SERVICE_KEY"] = "the-key-of-the-test" },
        };

        await using var service = await AgentServiceProcess.StartAsync(options, Token);
        using AgentServiceClient client = new(service.Handshake, "tests");

        (await client.GetServiceAsync(Token)).KeySet.Should().BeTrue();
    }

    [Fact]
    public async Task StartAsync_Should_SayWhyTheServiceCouldNotStart()
    {
        var start = () => AgentServiceProcess.StartAsync(ServiceProcessOptions.For(library, "--port", "none"), Token);

        // The service writes its options after what went wrong, and the client leaves them out.
        (await start.Should().ThrowAsync<AgentServiceException>())
            .WithMessage("The agent service ended with the exit code 2 before its handshake. The port 'none' is no number from 0 to 65535.")
            .Which.Status.Should().BeNull();
    }

    [Fact]
    public async Task StartAsync_Should_ShortenALongReason()
    {
        var name = new string('x', 600);
        var start = () => AgentServiceProcess.StartAsync(ServiceProcessOptions.For(library, "--provider", name), Token);

        (await start.Should().ThrowAsync<AgentServiceException>())
            .WithMessage($"The agent service ended with the exit code 2 before its handshake. The provider '{new string('x', 486)}...");
    }

    [Fact]
    public async Task StartAsync_Should_RefuseAProgramThatCannotBeStarted()
    {
        var start = () => AgentServiceProcess.StartAsync(new() { FileName = Path.Combine(root, "no-such-service") }, Token);

        (await start.Should().ThrowAsync<AgentServiceException>())
            .WithMessage("The agent service '*no-such-service' cannot be started.*")
            .WithInnerException<Win32Exception>();
    }

    [Fact]
    public async Task StartAsync_Should_RefuseAProgramThatWritesNoHandshake()
    {
        var start = () => AgentServiceProcess.StartAsync(new() { FileName = "dotnet", Arguments = ["--version"] }, Token);

        (await start.Should().ThrowAsync<AgentServiceException>())
            .WithMessage("The program 'dotnet' wrote no handshake of the agent service as the first line of its output. The text is no handshake of the agent service.")
            .WithInnerException<FormatException>();
    }

    [Fact]
    public async Task StartAsync_Should_EndAProgramThatWritesNothingInTime()
    {
        var start = () => AgentServiceProcess.StartAsync(silent() with { StartTimeout = TimeSpan.FromMilliseconds(500) }, Token);

        (await start.Should().ThrowAsync<AgentServiceException>())
            .WithMessage("The agent service wrote no handshake within 0.5 second(s), so its process was ended.");
    }

    [Fact]
    public async Task StartAsync_Should_EndTheProgram_When_TheStartIsCancelled()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Token);

        cancellation.CancelAfter(TimeSpan.FromMilliseconds(500));

        var start = () => AgentServiceProcess.StartAsync(silent(), cancellation.Token);

        await start.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task DisposeAsync_Should_EndTheProcess_When_TheServiceDoesNotStopInTime()
    {
        // No patience at all: the service is not even asked before its process is ended.
        var service = await AgentServiceProcess.StartAsync(ServiceProcessOptions.For(library, optionsOf()) with { StopTimeout = TimeSpan.Zero }, Token);

        await service.DisposeAsync();

        (await service.Exited).Should().NotBe(0);
    }

    [Fact]
    public async Task DisposeAsync_Should_GoOn_When_TheProcessOfTheServiceEndedAlready()
    {
        var service = await AgentServiceProcess.StartAsync(ServiceProcessOptions.For(library, optionsOf()), Token);

        using (var process = Process.GetProcessById(service.Id))
        {
            process.Kill();
            await process.WaitForExitAsync(Token);
        }

        // The service cannot be asked to stop any more, which is no failure of the client that is done with it.
        await service.DisposeAsync();

        service.Exited.IsCompletedSuccessfully.Should().BeTrue();
    }

    private string[] optionsOf() => ["--data", Path.Combine(root, "data"), "--endpoint-file", "none", "--address", "http://127.0.0.1:9/"];

    // A program that waits for its input, which never comes, and writes nothing meanwhile.
    private static ServiceProcessOptions silent() =>
        OperatingSystem.IsWindows()
            ? new() { FileName = "cmd.exe", Arguments = ["/c", "set /p line="] }
            : new() { FileName = "cat" };
}
