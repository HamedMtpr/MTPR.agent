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

    [Fact]
    public void Exception_Should_KeepTheStatus()
    {
        AgentServiceException exception = new(HttpStatusCode.Conflict, "Busy.");

        exception.Status.Should().Be(HttpStatusCode.Conflict);
        exception.Message.Should().Be("Busy.");
    }
}
