using System.Net;
using System.Net.Sockets;
using MTPR.Agent.Client;
using MTPR.Agent.Presentation.Services;

namespace MTPR.Agent.Presentation.Tests;

public sealed class ServiceConnectorTests : PresentationTest
{
    private static readonly string library = Path.Combine(AppContext.BaseDirectory, "MTPR.Agent.Service.dll");

    private static readonly Dictionary<string, string> noVariables = [];

    // The application tells its service which process it is, so that the service stops when the application ends.
    private static readonly string[] client = ["--client-process", Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture)];

    private string EndpointFile => Path.Combine(Root, "endpoint.json");

    [Fact]
    public async Task Connect_Should_StartAServiceOfItsOwn_WhenNoneRuns_AndStopItWhenTheApplicationIsDone()
    {
        string[] arguments = ["--data", Path.Combine(Root, "own"), "--endpoint-file", EndpointFile, "--address", "http://127.0.0.1:9/"];
        var options = ServiceConnector.Locate(Root, new Dictionary<string, string> { [ServiceConnector.ProgramVariable] = library }, arguments);

        options.EndpointFile.Should().Be(EndpointFile);
        options.Process!.FileName.Should().Be("dotnet");
        options.Process.Arguments.Should().Equal([library, .. arguments, .. client]);

        var connection = await new ServiceConnector(options).ConnectAsync(Token);

        connection.Started.Should().BeTrue();
        connection.Ended.IsCompleted.Should().BeFalse();
        connection.Client.Name.Should().Be("desktop");
        (await connection.Client.GetServiceAsync(Token)).Address.Should().Be("http://127.0.0.1:9/");

        // The service left its handshake where the application looks for a running service, so the next application uses this one.
        var second = await new ServiceConnector(options).ConnectAsync(Token);

        second.Started.Should().BeFalse();
        (await second.Client.GetServiceAsync(Token)).Sessions.Should().Be(0);

        await second.DisposeAsync();

        connection.Ended.IsCompleted.Should().BeFalse();

        await connection.DisposeAsync();
        await connection.Ended.WaitAsync(LongestWait, Token);

        File.Exists(EndpointFile).Should().BeFalse();
    }

    [Fact]
    public async Task Connect_Should_UseTheServiceThatRunsAlready()
    {
        var running = await StartAsync(OptionsOf("running") with { EndpointFile = EndpointFile });
        ServiceConnector connector = new(new() { EndpointFile = EndpointFile, ClientName = "second-window" });

        await using var connection = await connector.ConnectAsync(Token);

        connection.Started.Should().BeFalse();
        connection.Ended.IsCompleted.Should().BeFalse();
        connection.Client.Name.Should().Be("second-window");
        (await connection.Client.GetServiceAsync(Token)).Model.Should().Be("scripted");

        await connection.DisposeAsync();

        // The service was not started by the application, so it goes on when the application is done.
        running.StopRequested.IsCompleted.Should().BeFalse();
        (await ClientOf(running).GetServiceAsync(Token)).Sessions.Should().Be(0);
    }

    [Fact]
    public async Task Connect_Should_StartOneService_WhenTwoApplicationsLookForItAtTheSameMoment()
    {
        string[] arguments = ["--data", Path.Combine(Root, "shared"), "--endpoint-file", EndpointFile, "--address", "http://127.0.0.1:9/"];
        var options = ServiceConnector.Locate(Root, new Dictionary<string, string> { [ServiceConnector.ProgramVariable] = library }, arguments);

        var connections = await Task.WhenAll(
            new ServiceConnector(options).ConnectAsync(Token),
            new ServiceConnector(options with { ClientName = "second-window" }).ConnectAsync(Token));

        var started = connections.Should().ContainSingle(connection => connection.Started).Which;
        var used = connections.Should().ContainSingle(connection => !connection.Started).Which;

        // Both applications work with the one service, so each of them sees what the other one does there.
        var session = await started.Client.OpenSessionAsync(new(Workspace), Token);

        (await used.Client.GetSessionsAsync(Token)).Should().ContainSingle(known => known.Id == session.Id);

        await used.DisposeAsync();
        await started.DisposeAsync();
    }

    [Fact]
    public async Task Connect_Should_NotWaitWithoutEnd_ForAnotherApplicationThatLooksForTheService()
    {
        var turn = await Client.EndpointFile.TakeTurnAsync(EndpointFile, LongestWait, Token);
        var impatient = () => new ServiceConnector(new() { EndpointFile = EndpointFile, TurnTimeout = TimeSpan.Zero }).ConnectAsync(Token);

        (await impatient.Should().ThrowAsync<AgentServiceException>())
            .WithMessage("Another application still looks for the agent service, or starts it. Connect again when it is done.");

        // The other application is done, and the service that it started is found.
        await StartAsync(OptionsOf("running") with { EndpointFile = EndpointFile });
        turn.Dispose();

        await using var connection = await new ServiceConnector(new() { EndpointFile = EndpointFile }).ConnectAsync(Token);

        connection.Started.Should().BeFalse();
    }

    [Fact]
    public async Task Connect_Should_SayWhyItCannotLookForAService()
    {
        // A file has the name of the directory of the endpoint file, or a directory has the name of the endpoint file.
        var belowAFile = () => new ServiceConnector(new() { EndpointFile = Path.Combine(SettingsFile, "endpoint.json") }).ConnectAsync(Token);
        var overADirectory = () => new ServiceConnector(new() { EndpointFile = Workspace }).ConnectAsync(Token);

        (await belowAFile.Should().ThrowAsync<AgentServiceException>())
            .WithMessage("The application cannot look for a running agent service. *")
            .WithInnerException<IOException>();
        (await overADirectory.Should().ThrowAsync<AgentServiceException>())
            .WithMessage("The application cannot look for a running agent service. *")
            .WithInnerException<UnauthorizedAccessException>();
    }

    [Fact]
    public async Task Connect_Should_SayWhereItLookedForTheService_WhenNoneRunsAndNoneIsFound()
    {
        var options = ServiceConnector.Locate(Root, noVariables, []);

        options.Process.Should().BeNull();
        options.SearchedAt.Should().Be(Path.Combine(Root, "service"));
        options.EndpointFile.Should().Be(Client.EndpointFile.DefaultPath);

        var connect = () => new ServiceConnector(options with { EndpointFile = EndpointFile }).ConnectAsync(Token);

        (await connect.Should().ThrowAsync<AgentServiceException>()).WithMessage(
            $"No agent service runs, and the program of the agent service was not found in '{Path.Combine(Root, "service")}'. "
            + "Name the program in the environment variable MTPR_DESKTOP_SERVICE.");

        // An application that looks for no running service finds none either.
        var alone = () => new ServiceConnector(options with { EndpointFile = null }).ConnectAsync(Token);

        await alone.Should().ThrowAsync<AgentServiceException>();
    }

    [Theory]
    [InlineData("damaged")]
    [InlineData("left behind")]
    [InlineData("of another program")]
    public async Task Connect_Should_LookNoFurtherAtAFile_ThatLeadsToNoService(string file)
    {
        switch (file)
        {
            case "damaged":
                await File.WriteAllTextAsync(EndpointFile, "no handshake", Token);
                break;
            case "left behind":
                // A service that was ended without a chance to stop left its file behind, and nobody listens at its address any more.
                Client.EndpointFile.Write(EndpointFile, Host.Handshake with { Address = new($"http://127.0.0.1:{freePort()}/") });
                break;
            default:
                // Somebody answers at the address who does not know the secret, so it is not the service of the file.
                Client.EndpointFile.Write(EndpointFile, Host.Handshake with { Secret = "another-secret" });
                break;
        }

        var connect = () => new ServiceConnector(new() { EndpointFile = EndpointFile }).ConnectAsync(Token);

        (await connect.Should().ThrowAsync<AgentServiceException>()).WithMessage("No agent service runs, and the program of the agent service was not found in ''. *");
    }

    [Fact]
    public async Task Connect_Should_NotWaitWithoutEnd_ForSomebodyWhoListensAndDoesNotAnswer()
    {
        using TcpListener silent = new(IPAddress.Loopback, 0);

        silent.Start();
        Client.EndpointFile.Write(EndpointFile, Host.Handshake with { Address = new($"http://127.0.0.1:{((IPEndPoint)silent.LocalEndpoint).Port}/") });

        var impatient = () => new ServiceConnector(new() { EndpointFile = EndpointFile, AttachTimeout = TimeSpan.FromMilliseconds(300) }).ConnectAsync(Token);

        (await impatient.Should().ThrowAsync<AgentServiceException>()).WithMessage("No agent service runs, *");

        // A user who gives up before that ends the connecting.
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Token);

        cancellation.CancelAfter(TimeSpan.FromMilliseconds(300));

        var cancelled = () => new ServiceConnector(new() { EndpointFile = EndpointFile, AttachTimeout = LongestWait }).ConnectAsync(cancellation.Token);

        await cancelled.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public void Locate_Should_FindTheServiceNextToTheApplication()
    {
        var application = Path.Combine(Root, "application");
        var directory = Directory.CreateDirectory(Path.Combine(application, ServiceConnector.ProgramDirectory)).FullName;

        ServiceConnector.Locate(application, noVariables, []).Process.Should().BeNull();

        File.WriteAllText(Path.Combine(directory, "MTPR.Agent.Service.dll"), string.Empty);

        var asLibrary = ServiceConnector.Locate(application, noVariables, ["--port", "0"]).Process!;

        asLibrary.FileName.Should().Be("dotnet");
        asLibrary.Arguments.Should().Equal([Path.Combine(directory, "MTPR.Agent.Service.dll"), "--port", "0", .. client]);

        // The program of the system counts before the library, and the program that the environment names before both.
        File.WriteAllText(Path.Combine(directory, "MTPR.Agent.Service"), string.Empty);

        ServiceConnector.Locate(application, noVariables, []).Process!.FileName.Should().Be(Path.Combine(directory, "MTPR.Agent.Service"));

        File.WriteAllText(Path.Combine(directory, "MTPR.Agent.Service.exe"), string.Empty);

        ServiceConnector.Locate(application, noVariables, []).Process!.FileName.Should().Be(Path.Combine(directory, "MTPR.Agent.Service.exe"));
        ServiceConnector.Locate(application, new Dictionary<string, string> { [ServiceConnector.ProgramVariable] = "another-service" }, []).Process!.FileName
            .Should().Be("another-service");
        ServiceConnector.Locate(application, new Dictionary<string, string> { [ServiceConnector.ProgramVariable] = string.Empty }, []).Process!.FileName
            .Should().Be(Path.Combine(directory, "MTPR.Agent.Service.exe"));
    }

    [Fact]
    public void Locate_Should_LookForARunningServiceWhereTheServiceOfTheApplicationLeavesItsHandshake()
    {
        ServiceConnector.Locate(Root, noVariables, ["--endpoint-file", "none"]).EndpointFile.Should().BeNull();
        ServiceConnector.Locate(Root, noVariables, ["--port", "0", "--endpoint-file", EndpointFile]).EndpointFile.Should().Be(EndpointFile);
        ServiceConnector.Locate(Root, noVariables, ["--endpoint-file", "relative.json"]).EndpointFile.Should().Be(Path.GetFullPath("relative.json"));

        // An option without its value is left to the service, which says what is wrong with it.
        ServiceConnector.Locate(Root, noVariables, ["--endpoint-file"]).EndpointFile.Should().Be(Client.EndpointFile.DefaultPath);
    }

    [Fact]
    public void Locate_Should_NeedTheDirectoryOfTheApplication_ItsEnvironmentAndItsOptions()
    {
        var withoutDirectory = () => ServiceConnector.Locate(" ", noVariables, []);
        var withoutEnvironment = () => ServiceConnector.Locate(Root, null!, []);
        var withoutOptions = () => ServiceConnector.Locate(Root, noVariables, null!);

        withoutDirectory.Should().Throw<ArgumentException>();
        withoutEnvironment.Should().Throw<ArgumentNullException>();
        withoutOptions.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public async Task Connection_Should_NeedItsParts()
    {
        var client = ClientOf(Host);
        var withoutClient = () => new ServiceConnection(null!, true, Task.CompletedTask, () => ValueTask.CompletedTask);
        var withoutEnd = () => new ServiceConnection(client, true, null!, () => ValueTask.CompletedTask);
        var withoutStop = () => new ServiceConnection(client, true, Task.CompletedTask, null!);
        var withoutProcess = () => ServiceConnection.ToStarted(null!, "desktop");

        withoutClient.Should().Throw<ArgumentNullException>();
        withoutEnd.Should().Throw<ArgumentNullException>();
        withoutStop.Should().Throw<ArgumentNullException>();
        withoutProcess.Should().Throw<ArgumentNullException>();

        // The application leaves a service that ran already without stopping it, and lets go of its connections.
        var running = ServiceConnection.ToRunning(client);

        await running.DisposeAsync();

        var use = () => client.GetServiceAsync(Token);

        (await use.Should().ThrowAsync<AgentServiceException>()).WithInnerException<ObjectDisposedException>();
    }

    private static int freePort()
    {
        using TcpListener listener = new(IPAddress.Loopback, 0);

        listener.Start();

        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
