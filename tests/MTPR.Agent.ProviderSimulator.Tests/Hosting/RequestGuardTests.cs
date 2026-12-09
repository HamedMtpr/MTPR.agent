using System.Net;
using Microsoft.AspNetCore.Http;
using MTPR.Agent.ProviderSimulator.Hosting;
using Mtpr.TestUtilities;

namespace MTPR.Agent.ProviderSimulator.Tests.Hosting;

public sealed class RequestGuardTests : UnitTest
{
    [Theory]
    [InlineData("127.0.0.1", "127.0.0.1:8113")]
    [InlineData("127.0.0.1", "localhost:8113")]
    [InlineData("127.0.0.1", "LOCALHOST")]
    [InlineData("127.5.5.5", "127.0.0.1")]
    [InlineData("::1", "localhost:8113")]
    [InlineData("::ffff:127.0.0.1", "127.0.0.1:8113")]
    public void Refusal_Should_AcceptARequestOfTheLocalMachine(string remote, string host)
    {
        RequestGuard.Refusal(contextOf(remote, host)).Should().BeNull();
    }

    [Theory]
    [InlineData("192.168.1.20")]
    [InlineData("10.0.0.7")]
    [InlineData("8.8.8.8")]
    [InlineData("fe80::1")]
    [InlineData(null)]
    public void Refusal_Should_RefuseARequestFromAnotherMachine(string? remote)
    {
        var actual = RequestGuard.Refusal(contextOf(remote, "127.0.0.1:8113"));

        actual.Should().Be("The provider simulator answers the local machine only.");
    }

    [Fact]
    public void Refusal_Should_RefuseARequestThatNamesAnOrigin()
    {
        var context = contextOf("127.0.0.1", "127.0.0.1:8113");

        context.Request.Headers.Origin = "http://127.0.0.1:8113";

        RequestGuard.Refusal(context).Should().Be("The provider simulator does not answer the pages of a browser.");
    }

    [Theory]
    [InlineData("example.com")]
    [InlineData("127.0.0.1.example.com:8113")]
    [InlineData("192.168.1.20:8113")]
    [InlineData("")]
    public void Refusal_Should_RefuseARequestThatIsAddressedByAnotherName(string host)
    {
        var actual = RequestGuard.Refusal(contextOf("127.0.0.1", host));

        actual.Should().Be("The provider simulator is addressed as 127.0.0.1 or as localhost.");
    }

    private static DefaultHttpContext contextOf(string? remote, string host)
    {
        DefaultHttpContext context = new();

        context.Connection.RemoteIpAddress = remote is null ? null : IPAddress.Parse(remote);
        context.Request.Host = new(host);

        return context;
    }
}
