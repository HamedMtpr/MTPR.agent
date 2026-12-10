using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using MTPR.Agent.Core.Models;
using MTPR.Agent.ProviderSimulator.Models;
using MTPR.Agent.ProviderSimulator.Recordings;

namespace MTPR.Agent.ProviderSimulator.Tests;

public sealed class SimulatorHostTests : SimulatorTest
{
    [Fact]
    public async Task StartAsync_Should_ListenOnTheLocalMachineOnly()
    {
        var simulator = await StartAsync();

        simulator.Address.Scheme.Should().Be("http");
        simulator.Address.Host.Should().Be("127.0.0.1");
        simulator.Address.Port.Should().BePositive();
        simulator.Address.AbsolutePath.Should().Be("/");

        // Whatever other address this machine has, nothing listens there on the port of the simulator.
        var others = NetworkInterface.GetAllNetworkInterfaces()
            .Where(network => network.OperationalStatus == OperationalStatus.Up)
            .SelectMany(network => network.GetIPProperties().UnicastAddresses)
            .Select(unicast => unicast.Address)
            .Where(address => address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(address))
            .ToList();

        foreach (var address in others)
        {
            using Socket socket = new(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            using var patience = CancellationTokenSource.CreateLinkedTokenSource(Token);

            patience.CancelAfter(TimeSpan.FromSeconds(2));

            var connect = async () => await socket.ConnectAsync(address, simulator.Address.Port, patience.Token);

            await connect.Should().ThrowAsync<Exception>($"{address} is not the local machine alone");
        }
    }

    [Fact]
    public async Task StartAsync_Should_WriteTheAddressNextToTheDatabase_AndRemoveItAtTheEnd()
    {
        StringWriter log = new();
        var simulator = await StartAsync(Options with { Output = log, RunName = "first" });
        var endpoint = simulator.DatabasePath + ".endpoint";

        simulator.DatabasePath.Should().Be(Path.GetFullPath(PathOf("simulator.db")));
        simulator.Run.Should().Be("first");
        (await File.ReadAllTextAsync(endpoint, Token)).Should().Be(simulator.Address.ToString());
        log.ToString().Should().Contain("Run 'first' started. A responder answers its requests.")
            .And.Contain($"The provider simulator listens on {simulator.Address} and keeps its exchanges in '{simulator.DatabasePath}'.");

        await simulator.DisposeAsync();
        await simulator.DisposeAsync();

        File.Exists(endpoint).Should().BeFalse();
        File.Exists(simulator.DatabasePath).Should().BeTrue();
    }

    [Fact]
    public async Task StartAsync_Should_NameARunAfterTheTimeOfItsStart_WithANumberWhenTheNameIsTaken()
    {
        FixedClock clock = new(new(2026, 12, 9, 18, 6, 0, TimeSpan.Zero));
        var first = await StartAsync(Options with { TimeProvider = clock });

        first.Run.Should().Be("run-20261209-180600");
        await first.DisposeAsync();

        var second = await StartAsync(Options with { TimeProvider = clock });

        second.Run.Should().Be("run-20261209-180600-2");
        (await ClientOf(second).RunsAsync(Token)).Select(run => (run.Name, run.CreatedAt, run.Current)).Should().Equal(
            ("run-20261209-180600", clock.GetUtcNow(), false),
            ("run-20261209-180600-2", clock.GetUtcNow(), true));
    }

    [Fact]
    public async Task StartAsync_Should_LogWhatHappensToARequest()
    {
        StringWriter log = new();
        var options = Options with { Output = log, RunName = "logged", Replay = new Recording { Run = "script", Exchanges = [new() { Answer = SimulatedAnswer.Of("Hello") }, new() { Answer = SimulatedAnswer.Failing(FailureKind.Status, 503) }] } };
        var simulator = await StartAsync(options);
        var model = ModelOf(simulator, ProviderProfile.OpenAi);
        var request = RequestOf("gpt-4o", (ChatRole.User, "Hi"));

        await model.CompleteAsync(request, Token);

        var failing = () => model.CompleteAsync(request, Token);
        var refused = () => model.CompleteAsync(request, Token);

        await failing.Should().ThrowAsync<Exception>();
        await refused.Should().ThrowAsync<Exception>();

        log.ToString().ReplaceLineEndings("\n").Should().Be(
            $"""
            The recording 'script' with 2 exchange(s) was stored.
            Run 'logged' started. The recording 'script' answers its requests.
            The provider simulator listens on {simulator.Address} and keeps its exchanges in '{simulator.DatabasePath}'.
            Request 3: call 1 of the run 'logged' to 'openai', model 'gpt-4o', about 1 tokens.
            Request 3: answered by 'replay' with about 2 tokens.
            Request 4: call 2 of the run 'logged' to 'openai', model 'gpt-4o', about 1 tokens.
            Request 4: failed by 'replay' as 'Status'.
            Request 5: call 3 of the run 'logged' to 'openai', model 'gpt-4o', about 1 tokens.
            Request 5: failed by 'replay' as 'Status'. The recording 'script' holds 2 exchange(s), and this is request 3 of the run.

            """.ReplaceLineEndings("\n"));
    }

    [Fact]
    public async Task StartAsync_Should_Refuse_When_ThePortIsTaken()
    {
        var first = await StartAsync();

        var actual = () => SimulatorHost.StartAsync(Options with { Port = first.Address.Port, DatabasePath = PathOf("second.db") }, Token);

        (await actual.Should().ThrowAsync<SimulatorException>().WithMessage($"The simulator cannot listen on the port {first.Address.Port}. *"))
            .Which.Problem.Should().Be(SimulatorProblem.Conflict);

        // What the start had opened is closed again: the database of the simulator that did not start can be used and removed.
        File.Exists(PathOf("second.db.endpoint")).Should().BeFalse();
        await (await StartAsync(Options with { DatabasePath = PathOf("second.db") })).DisposeAsync();
        File.Delete(PathOf("second.db"));
    }

    [Fact]
    public async Task StartAsync_Should_Refuse_When_AnotherSimulatorUsesTheDatabase()
    {
        var first = await StartAsync();

        var actual = () => SimulatorHost.StartAsync(Options, Token);

        (await actual.Should().ThrowAsync<SimulatorException>().WithMessage($"The database '{first.DatabasePath}' cannot be used. Another simulator uses it."))
            .Which.Problem.Should().Be(SimulatorProblem.Conflict);
        (await File.ReadAllTextAsync(first.DatabasePath + ".endpoint", Token)).Should().Be(first.Address.ToString());
        (await ClientOf(first).StatusAsync(Token)).Run.Should().Be(first.Run);
    }

    [Fact]
    public async Task StartAsync_Should_Refuse_When_TheNameOfTheRunIsTaken()
    {
        await (await StartAsync(Options with { RunName = "taken" })).DisposeAsync();

        var taken = () => SimulatorHost.StartAsync(Options with { RunName = "taken" }, Token);
        var invalid = () => SimulatorHost.StartAsync(Options with { RunName = "not a name" }, Token);

        (await taken.Should().ThrowAsync<SimulatorException>().WithMessage("A run with the name 'taken' exists already.")).Which.Problem.Should().Be(SimulatorProblem.Conflict);
        (await invalid.Should().ThrowAsync<SimulatorException>()).Which.Problem.Should().Be(SimulatorProblem.Invalid);

        // The database is free again after a start that failed.
        (await StartAsync(Options with { RunName = "free" })).Run.Should().Be("free");
    }

    [Fact]
    public async Task StartAsync_Should_Refuse_When_ItIsCancelled()
    {
        using CancellationTokenSource cancelled = new();

        await cancelled.CancelAsync();

        var actual = () => SimulatorHost.StartAsync(Options, cancelled.Token);

        await actual.Should().ThrowAsync<OperationCanceledException>();
        (await StartAsync()).Address.Port.Should().BePositive();
    }

    [Fact]
    public async Task StartAsync_Should_RejectMissingOptions()
    {
        var missing = () => SimulatorHost.StartAsync(null!, Token);
        var simulator = await StartAsync();
        var profile = () => simulator.UrlOf(null!);

        await missing.Should().ThrowAsync<ArgumentNullException>();
        profile.Should().Throw<ArgumentNullException>();
    }

    [Theory]
    [InlineData(-1, "The port is a number from 0 to 65535.")]
    [InlineData(65536, "The port is a number from 0 to 65535.")]
    public async Task StartAsync_Should_RejectAPortThatIsNone(int port, string expected)
    {
        var actual = () => SimulatorHost.StartAsync(Options with { Port = port }, Token);

        (await actual.Should().ThrowAsync<SimulatorException>().WithMessage(expected)).Which.Problem.Should().Be(SimulatorProblem.Invalid);
        File.Exists(PathOf("simulator.db")).Should().BeFalse();
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
