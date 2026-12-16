using System.Net;
using Microsoft.AspNetCore.Http;
using MTPR.Agent.Service.Protocol;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Service.Tests;

public sealed class AccessGuardTests : UnitTest
{
    private const string secret = "the-secret";

    [Fact]
    public void Guard_Should_LetARequestOfTheLocalMachineWithTheSecretPass()
    {
        AccessGuard.Refusal(contextOf(), secret).Should().BeNull();
        AccessGuard.Refusal(contextOf(host: "LOCALHOST"), secret).Should().BeNull();
        AccessGuard.Refusal(contextOf(remote: IPAddress.IPv6Loopback), secret).Should().BeNull();

        // A page that the service serves itself names the service as its origin.
        AccessGuard.Refusal(contextOf(origin: "http://127.0.0.1:5000"), secret).Should().BeNull();
    }

    [Fact]
    public void Guard_Should_RefuseARequestFromAnotherMachine()
    {
        var expected = (403, "The agent service answers the local machine only.");

        AccessGuard.Refusal(contextOf(remote: IPAddress.Parse("192.168.1.20")), secret).Should().Be(expected);
        AccessGuard.Refusal(contextOf(withoutRemote: true), secret).Should().Be(expected);
    }

    [Fact]
    public void Guard_Should_RefuseAnotherHostName()
    {
        // A page can give a name of its own site to the loopback address, and its requests then carry that name.
        AccessGuard.Refusal(contextOf(host: "attacker.example"), secret).Should().Be((403, "The agent service is addressed as 127.0.0.1 or as localhost."));
    }

    [Theory]
    [InlineData("https://attacker.example")]
    [InlineData("http://localhost:5000")]
    [InlineData("null")]
    public void Guard_Should_RefuseThePagesOfOtherSites(string origin)
    {
        AccessGuard.Refusal(contextOf(origin: origin), secret).Should().Be((403, "The agent service does not answer the pages of other sites."));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Basic dGhlLXNlY3JldA==")]
    [InlineData("bearer the-secret")]
    [InlineData("Bearer the-secre")]
    [InlineData("Bearer the-secret ")]
    [InlineData("Bearer another-se")]
    public void Guard_Should_RefuseARequestWithoutTheSecret(string? authorization)
    {
        AccessGuard.Refusal(contextOf(authorization: authorization), secret).Should().Be((401, "The request needs the secret of the agent service."));
    }

    private static DefaultHttpContext contextOf(
        IPAddress? remote = null,
        bool withoutRemote = false,
        string host = "127.0.0.1",
        string? origin = null,
        string? authorization = "Bearer " + secret)
    {
        DefaultHttpContext context = new();

        context.Connection.RemoteIpAddress = withoutRemote ? null : remote ?? IPAddress.Loopback;
        context.Request.Scheme = "http";
        context.Request.Host = new HostString(host, 5000);

        if (origin is not null)
        {
            context.Request.Headers.Origin = origin;
        }

        if (authorization is not null)
        {
            context.Request.Headers.Authorization = authorization;
        }

        return context;
    }
}
