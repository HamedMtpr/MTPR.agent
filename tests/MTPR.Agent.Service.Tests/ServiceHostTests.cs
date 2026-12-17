using System.Net;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using MTPR.Agent.Client;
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

    /// <summary>
    /// A service of a provider that speaks the chat completions of OpenAI and answers every call with the same text.
    /// </summary>
    private sealed class FakeProvider : IAsyncDisposable
    {
        private readonly WebApplication application;

        private FakeProvider(WebApplication application)
        {
            this.application = application;
        }

        public Uri Address => new(application.Urls.Single() + "/v1/");

        public List<string> Paths { get; } = [];

        public List<string> Authorizations { get; } = [];

        public static async Task<FakeProvider> StartAsync(string answer)
        {
            var builder = WebApplication.CreateEmptyBuilder(new());

            builder.WebHost.UseKestrelCore().ConfigureKestrel(kestrel => kestrel.Listen(IPAddress.Loopback, 0));

            FakeProvider provider = new(builder.Build());
            var body = $$$"""
                {"id":"call-1","object":"chat.completion","choices":[{"index":0,"message":{"role":"assistant","content":"{{{answer}}}"},"finish_reason":"stop"}],
                 "usage":{"prompt_tokens":10,"completion_tokens":5,"total_tokens":15}}
                """;

            provider.application.Run(async context =>
            {
                lock (provider.Paths)
                {
                    provider.Paths.Add(context.Request.Path.ToString());
                    provider.Authorizations.Add(context.Request.Headers.Authorization.ToString());
                }

                context.Response.ContentType = "application/json";
                await context.Response.WriteAsync(body, Encoding.UTF8, context.RequestAborted);
            });

            await provider.application.StartAsync(TestContext.Current.CancellationToken);

            return provider;
        }

        public async ValueTask DisposeAsync()
        {
            await application.StopAsync();
            await application.DisposeAsync();
        }
    }
}
