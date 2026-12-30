using System.Net;
using MTPR.Agent.Client;
using MTPR.Agent.Service.Tests.TestDoubles;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Service.Tests;

public sealed class ClientTests : UnitTest
{
    private static readonly ServiceHandshake handshake = new(ServiceProtocol.Version, new("http://127.0.0.1:5000/"), "the-secret");

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public void Client_Should_NeedAHandshakeAndAName()
    {
        var withoutHandshake = () => new AgentServiceClient(null!, "console");
        var withoutName = () => new AgentServiceClient(handshake, " ");

        withoutHandshake.Should().Throw<ArgumentNullException>();
        withoutName.Should().Throw<ArgumentException>();

        using AgentServiceClient client = new(handshake, "console");

        client.Name.Should().Be("console");
        client.ReconnectAttempts.Should().Be(5);
        client.ReconnectDelay.Should().Be(TimeSpan.FromSeconds(1));
    }

    [Theory]
    [InlineData("""{"error":"The session is gone."}""", "The session is gone.")]
    [InlineData("<html>Bad gateway</html>", "The agent service answered with the status 502.")]
    [InlineData("{}", "The agent service answered with the status 502.")]
    [InlineData("null", "The agent service answered with the status 502.")]
    public async Task Client_Should_SayWhatTheServiceRefused(string body, string message)
    {
        using AgentServiceClient client = new(handshake, "console", new StubHandler(HttpStatusCode.BadGateway, body));

        var act = () => client.GetServiceAsync(Token);

        var refused = (await act.Should().ThrowAsync<AgentServiceException>()).Which;

        refused.Message.Should().Be(message);
        refused.Status.Should().Be(HttpStatusCode.BadGateway);
    }

    [Theory]
    [InlineData("", null)]
    [InlineData(""", "keyRevision": null""", null)]
    [InlineData(""", "keyRevision": "84e967ba", "addedLater": { "to": ["the version"] }""", "84e967ba")]
    public async Task Client_Should_ReadTheAnswersOfAnEarlierAndOfALaterServiceOfItsVersion(string fields, string? revision)
    {
        const string address = "https://api.gapgpt.app/v1/";
        const string found = "The model 'scripted' answered.";

        var described = $$"""
            { "protocol": 1, "agent": "1.0.0.0", "provider": "gapgpt", "address": "{{address}}", "keySet": true, "model": "scripted", "approvalTimeoutSeconds": null, "sessions": 0{{fields}} }
            """;
        var checkedIt = $$"""
            { "succeeded": true, "provider": "gapgpt", "address": "{{address}}", "model": "scripted", "keySet": true, "seconds": 0.5, "finding": "{{found}}"{{fields}} }
            """;
        using AgentServiceClient asks = new(handshake, "console", new StubHandler(HttpStatusCode.OK, described));
        using AgentServiceClient checks = new(handshake, "console", new StubHandler(HttpStatusCode.OK, checkedIt));

        var service = await asks.GetServiceAsync(Token);
        var check = await checks.CheckProviderAsync(Token);

        service.Should().Be(new ServiceInfo(1, "1.0.0.0", "gapgpt", address, KeySet: true, "scripted", null, 0) { KeyRevision = revision });
        check.Should().Be(new CheckInfo(true, "gapgpt", address, "scripted", KeySet: true, 0.5, found) { KeyRevision = revision });
    }

    [Fact]
    public async Task Client_Should_SayThatTheServiceCannotBeReached()
    {
        using AgentServiceClient client = new(handshake, "console", new StubHandler(HttpStatusCode.OK, "{}", unreachable: true));

        var act = () => client.GetSettingsAsync(Token);

        var failed = (await act.Should().ThrowAsync<AgentServiceException>()).WithMessage("The agent service cannot be reached.").Which;

        failed.Status.Should().BeNull();
        failed.InnerException.Should().BeOfType<HttpRequestException>();
    }

    [Fact]
    public async Task Client_Should_SayThatItWasClosed_ToWhateverStillWaitsForAnAnswer()
    {
        const string message = "The client of the agent service was closed before an answer came.";

        AgentServiceClient client = new(handshake, "console", new SilentHandler());
        var waiting = client.GetServiceAsync(Token);

        client.Dispose();

        var act = () => waiting;
        var ended = (await act.Should().ThrowAsync<AgentServiceException>()).WithMessage(message).Which;

        ended.Status.Should().BeNull();
        ended.InnerException.Should().BeAssignableTo<OperationCanceledException>();

        // A request that comes later is not sent any more, and says the same.
        var late = () => client.GetServiceAsync(Token);

        (await late.Should().ThrowAsync<AgentServiceException>()).WithMessage(message).WithInnerException<ObjectDisposedException>();
    }

    [Fact]
    public async Task Client_Should_LeaveARequestThatItsCallerCancelledToTheCaller()
    {
        using var cancelled = CancellationTokenSource.CreateLinkedTokenSource(Token);
        using AgentServiceClient client = new(handshake, "console", new SilentHandler());
        var waiting = client.GetServiceAsync(cancelled.Token);

        await cancelled.CancelAsync();

        var act = () => waiting;

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task Follow_Should_TryAgain_AndGiveUp_WhenTheServiceCannotBeReached()
    {
        StubHandler handler = new(HttpStatusCode.OK, "{}", unreachable: true);
        using AgentServiceClient client = new(handshake, "console", handler) { ReconnectAttempts = 2, ReconnectDelay = TimeSpan.FromMilliseconds(10) };

        var act = async () =>
        {
            await foreach (var _ in client.FollowAsync("session-1", 0, Token))
            {
            }
        };

        (await act.Should().ThrowAsync<AgentServiceException>()).WithMessage("The agent service cannot be reached.");
        handler.Requests.Should().Be(3);
    }

    [Fact]
    public async Task Follow_Should_End_WhenTheSessionIsGone_AndFail_WhenTheServiceRefusesTheEvents()
    {
        using AgentServiceClient gone = new(handshake, "console", new StubHandler(HttpStatusCode.NotFound, """{"error":"No session."}"""));
        using AgentServiceClient refused = new(handshake, "console", new StubHandler(HttpStatusCode.Unauthorized, """{"error":"No secret."}"""));

        var events = await gone.FollowAsync("session-1", 0, Token).ToListAsync(Token);
        var act = async () => await refused.FollowAsync("session-1", 0, Token).ToListAsync(Token);

        events.Should().BeEmpty();
        (await act.Should().ThrowAsync<AgentServiceException>()).WithMessage("No secret.").Which.Status.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData(4, "run-1-approval-1", true)]
    [InlineData(9, "run-1-approval-2", false)]
    [InlineData(10, "run-1-approval-3", true)]
    [InlineData(11, "run-1-approval-4", false)]
    public void Session_Should_KnowWhichRequestsWereDecided_WhenTheServiceDescribedIt(long sequence, string approval, bool expected)
    {
        DateTimeOffset time = new(2026, 12, 30, 12, 0, 0, TimeSpan.Zero);

        // One request of the run waited by then. An answer decided the one before it, the run ended the one after it, and another one came later.
        RunInfo run = new("run-1", "session-1", new("message", "Greet Ada.", "general", "", ""), "console", time, "running", null, [requestOf("run-1-approval-2")]);
        SessionInfo session = new("session-1", "/workspace", "run-1", 10, [run]);
        ServiceEvent requested = new() { Sequence = sequence, Type = ServiceEventTypes.ApprovalRequested, Time = time, Run = "run-1", Approval = requestOf(approval) };

        session.WasDecided(requested).Should().Be(expected);

        ApprovalInfo requestOf(string id) => new(id, "run-1", "read_file", "Read 'README.md'.", time, null);
    }

    [Fact]
    public void Session_Should_NeedTheRequestThatWasDecided()
    {
        SessionInfo session = new("session-1", "/workspace", null, 0, []);

        var withoutRequest = () => session.WasDecided(null!);

        withoutRequest.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Exception_Should_KeepTheStatus()
    {
        AgentServiceException exception = new(HttpStatusCode.Conflict, "Busy.");

        exception.Status.Should().Be(HttpStatusCode.Conflict);
        exception.Message.Should().Be("Busy.");
    }
}
