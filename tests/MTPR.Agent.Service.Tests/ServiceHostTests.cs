using MTPR.Agent.Client;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Hosting;
using MTPR.Agent.Service.Tests.TestDoubles;

namespace MTPR.Agent.Service.Tests;

public sealed class ServiceHostTests : ServiceTest
{
    [Fact]
    public async Task Service_Should_DescribeItself()
    {
        var actual = await Client.GetServiceAsync(Token);

        actual.Should().Be(new ServiceInfo(
            ServiceProtocol.Version,
            typeof(ServiceHost).Assembly.GetName().Version!.ToString(),
            "gapgpt",
            "http://127.0.0.1:9/gapgpt/v1/",
            KeySet: false,
            Model: "scripted",
            ApprovalTimeoutSeconds: 600,
            Sessions: 0));

        // The handshake names the loopback address, and the secret holds 32 random bytes.
        Host.Handshake.Protocol.Should().Be(ServiceProtocol.Version);
        Host.Handshake.Address.Host.Should().Be("127.0.0.1");
        Host.Handshake.Address.AbsolutePath.Should().Be("/");
        Convert.FromBase64String(Host.Handshake.Secret.Replace('-', '+').Replace('_', '/') + "=").Should().HaveCount(32);
    }

    [Fact]
    public async Task Service_Should_SayThatItHoldsAKey_WithoutShowingIt_AndThatRequestsWaitWithoutEnd()
    {
        var host = await StartAsync(OptionsOf("other") with { Key = "sk-the-key-of-the-service", ApprovalTimeout = Timeout.InfiniteTimeSpan });

        using var http = RawClient(host.Handshake);
        var text = await http.GetStringAsync("v1/service", Token);
        var actual = await ClientOf(host).GetServiceAsync(Token);

        actual.KeySet.Should().BeTrue();
        actual.ApprovalTimeoutSeconds.Should().BeNull();
        text.Should().NotContain("sk-the-key-of-the-service");
    }

    [Fact]
    public async Task Service_Should_CallTheProviderOfItsOptions_WithItsKey()
    {
        await using FakeProvider provider = await FakeProvider.StartAsync(Answer);
        var host = await StartAsync(OptionsOf("provider") with
        {
            Provider = "openai-compatible",
            Address = provider.Address,
            Key = "sk-the-key-of-the-service",
            Models = null,
        });
        var client = ClientOf(host);
        var session = await client.OpenSessionAsync(new(Workspace), Token);

        await client.StartRunAsync(session.Id, TaskRequest.Coding("What does the sample do?"), Token);

        var ended = (await EventsUntilEndAsync(session.Id, client: client))[^1];

        ended.Result!.Status.Should().Be("succeeded");
        ended.Result.Summary.Should().Be(Answer);
        ended.Result.Usage!.PromptTokens.Should().Be(10);
        provider.Paths.Should().AllBe("/v1/chat/completions");
        provider.Authorizations.Should().AllBe("Bearer sk-the-key-of-the-service");
    }

    [Fact]
    public async Task StopService_Should_TellTheHostThatAClientAskedItToStop()
    {
        Host.StopRequested.IsCompleted.Should().BeFalse();

        await Client.StopServiceAsync(Token);

        await Host.StopRequested.WaitAsync(LongestRun, Token);
    }

    [Fact]
    public async Task Dispose_Should_EndTheRuns_AndLetTheirFollowersSeeTheEnd()
    {
        Models.Enqueue(new ScriptedModel(ScriptedModel.Forever));
        var session = await OpenAsync();

        await Client.StartRunAsync(session.Id, TaskRequest.Coding("What does the sample do?"), Token);

        List<ServiceEvent> events = [];
        TaskCompletionSource first = new(TaskCreationOptions.RunContinuationsAsynchronously);
        var following = Task.Run(
            async () =>
            {
                await foreach (var happened in Client.FollowAsync(session.Id, 0, Token))
                {
                    events.Add(happened);
                    first.TrySetResult();

                    if (happened.Type == ServiceEventTypes.RunEnded)
                    {
                        break;
                    }
                }
            },
            Token);

        await first.Task.WaitAsync(LongestRun, Token);
        await Host.DisposeAsync();
        await following.WaitAsync(LongestRun, Token);

        events[^1].Type.Should().Be(ServiceEventTypes.RunEnded);
        events[^1].Result!.Status.Should().Be("cancelled");

        // A service that stopped stops only once.
        await Host.DisposeAsync();
    }

    [Fact]
    public async Task Start_Should_Fail_WhenThePortIsInUse()
    {
        var port = Host.Handshake.Address.Port;

        var act = () => StartAsync(OptionsOf("second") with { Port = port });

        (await act.Should().ThrowAsync<ServiceException>()).WithMessage($"The agent service cannot listen on the port {port}. *")
            .WithInnerException<IOException>();
    }

    [Fact]
    public async Task Start_Should_Fail_WhenTheDataDirectoryCannotBeUsed()
    {
        var file = Path.Combine(Root, "a-file");

        await File.WriteAllTextAsync(file, "not a directory", Token);

        var act = () => StartAsync(OptionsOf() with { DataDirectory = file });

        (await act.Should().ThrowAsync<ServiceException>()).WithMessage($"The data directory '{file}' of the agent service cannot be used. *");
    }

    [Fact]
    public async Task Start_Should_Fail_WhenAFileOfTheDataDirectoryCannotBeUsed()
    {
        var data = Directory.CreateDirectory(Path.Combine(Root, "occupied")).FullName;
        var act = () => StartAsync(OptionsOf("occupied"));

        // Another program holds a file of the service.
        using (FileStream held = new(Path.Combine(data, "defaults.json"), FileMode.Create, FileAccess.ReadWrite, FileShare.None))
        {
            (await act.Should().ThrowAsync<ServiceException>())
                .WithMessage($"The data directory '{data}' of the agent service cannot be used. *")
                .WithInnerException<IOException>();
        }

        // Something that is no file has the name of one.
        File.Delete(Path.Combine(data, "defaults.json"));
        Directory.CreateDirectory(Path.Combine(data, "defaults.json"));

        (await act.Should().ThrowAsync<ServiceException>()).WithInnerException<UnauthorizedAccessException>();

        Directory.Delete(Path.Combine(data, "defaults.json"));
        File.Delete(Path.Combine(data, "service.lock"));
        Directory.CreateDirectory(Path.Combine(data, "service.lock"));

        (await act.Should().ThrowAsync<ServiceException>()).WithInnerException<UnauthorizedAccessException>();
    }

    [Fact]
    public async Task Start_Should_Fail_WhenAnotherServiceWorksWithTheDataDirectory()
    {
        var act = () => StartAsync(OptionsOf() with { DirectoryTimeout = TimeSpan.Zero });

        // Two services with one directory would each write the settings and the provider that the clients of the other one chose.
        (await act.Should().ThrowAsync<ServiceException>())
            .WithMessage($"Another agent service works with the data directory '{DataDirectory}'. Use that service, stop it, or name another data directory.");
        (await Client.GetServiceAsync(Token)).Sessions.Should().Be(0);
    }

    [Fact]
    public async Task Start_Should_WaitForAServiceThatStillStops_AndTakeItsDataDirectoryAfterIt()
    {
        Models.Enqueue(new ScriptedModel(ScriptedModel.Forever));

        var session = await OpenAsync();

        await Client.StartRunAsync(session.Id, TaskRequest.Coding("What does the sample do?"), Token);
        await FirstAsync(session.Id, happened => happened.Kind == "modelRequested");

        // The first look at the directory is made before the method returns, so the service waits from here on.
        var starting = StartAsync(OptionsOf());

        starting.IsCompleted.Should().BeFalse();

        await Host.DisposeAsync();

        var next = await starting.WaitAsync(LongestRun, Token);

        // The run of the service before ended with its audit log, and the next service writes its own after it.
        (await ClientOf(next).GetServiceAsync(Token)).Sessions.Should().Be(0);
        AuditEntries().Should().NotBeEmpty();
    }

    [Fact]
    public async Task Start_Should_LeaveTheDataDirectoryToTheNextService_WhenItFails()
    {
        var options = OptionsOf("shared");
        var onAPortInUse = () => StartAsync(options with { Port = Host.Handshake.Address.Port });
        var withAnUnknownProvider = () => StartAsync(options with { Provider = "mistral" });
        var withoutPatience = () => ServiceHost.StartAsync(options, new CancellationToken(canceled: true));

        await onAPortInUse.Should().ThrowAsync<ServiceException>();
        (await withAnUnknownProvider.Should().ThrowAsync<HostingException>()).WithMessage("The provider 'mistral' is not known. *");
        await withoutPatience.Should().ThrowAsync<OperationCanceledException>();

        (await ClientOf(await StartAsync(options)).GetServiceAsync(Token)).Sessions.Should().Be(0);
    }

    [Fact]
    public async Task Start_Should_Fail_WhenTheEndpointFileCannotBeWritten()
    {
        var options = OptionsOf("unwritable");

        // A directory has the name of the file, or a file has the name of its directory.
        var overADirectory = () => StartAsync(options with { EndpointFile = Workspace });
        var belowAFile = () => StartAsync(options with { EndpointFile = Path.Combine(SettingsFile, "endpoint.json") });

        (await overADirectory.Should().ThrowAsync<ServiceException>())
            .WithMessage($"The endpoint file '{Workspace}' of the agent service cannot be written. *")
            .WithInnerException<UnauthorizedAccessException>();
        (await belowAFile.Should().ThrowAsync<ServiceException>()).WithInnerException<IOException>();

        // A service that cannot be found is stopped again, so the next one gets the data directory.
        (await ClientOf(await StartAsync(options)).GetServiceAsync(Token)).Sessions.Should().Be(0);
    }

    [Fact]
    public async Task Start_Should_NeedOptions()
    {
        var act = () => ServiceHost.StartAsync(null!, Token);

        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact]
    public async Task EndpointFile_Should_HoldTheHandshake_WhileTheServiceRuns()
    {
        var file = Path.Combine(Root, "endpoint", "endpoint.json");
        var host = await StartAsync(OptionsOf("endpoint") with { EndpointFile = file });

        EndpointFile.Read(file).Should().Be(host.Handshake);

        if (!OperatingSystem.IsWindows())
        {
            File.GetUnixFileMode(file).Should().Be(UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }

        await host.DisposeAsync();

        File.Exists(file).Should().BeFalse();
    }

    [Fact]
    public async Task EndpointFile_Should_BeRemoved_BeforeTheServiceEndsItsRuns()
    {
        var file = Path.Combine(Root, "endpoint.json");
        TaskCompletionSource called = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<bool> found = new(TaskCreationOptions.RunContinuationsAsynchronously);

        // The model works until its run is stopped, and looks for the file at that moment.
        Func<CancellationToken, Task<LanguageModelResponse>> untilTheStop = async cancellationToken =>
        {
            called.TrySetResult();

            try
            {
                return await ScriptedModel.Forever(cancellationToken);
            }
            finally
            {
                found.TrySetResult(File.Exists(file));
            }
        };

        Models.Enqueue(new ScriptedModel(untilTheStop));

        var host = await StartAsync(OptionsOf("endpoint") with { EndpointFile = file });
        var client = ClientOf(host);
        var session = await client.OpenSessionAsync(new(Workspace), Token);

        await client.StartRunAsync(session.Id, TaskRequest.Coding("What does the sample do?"), Token);
        await called.Task.WaitAsync(LongestRun, Token);

        File.Exists(file).Should().BeTrue();

        await host.DisposeAsync();

        // Whoever looks for a service while this one still ends its runs finds none, and not one that ends a moment later.
        (await found.Task.WaitAsync(LongestRun, Token)).Should().BeFalse();
    }

    [Fact]
    public async Task EndpointFile_Should_Stay_WhenAnotherServiceWroteItsHandshakeIntoIt()
    {
        var file = Path.Combine(Root, "endpoint.json");
        var first = await StartAsync(OptionsOf("first") with { EndpointFile = file });
        var second = await StartAsync(OptionsOf("second") with { EndpointFile = file });

        await first.DisposeAsync();

        EndpointFile.Read(file).Should().Be(second.Handshake);

        await second.DisposeAsync();

        File.Exists(file).Should().BeFalse();
    }
}
