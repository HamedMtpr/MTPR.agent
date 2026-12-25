using System.Text.Json;
using System.Text.Json.Nodes;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models.Security;
using MTPR.Agent.Hosting.Tests.TestDoubles;

namespace MTPR.Agent.Hosting.Tests;

public sealed class SessionOwnSettingsTests : HostingTest
{
    private const string client = "tests";
    private const string answer = "The sample greets people.";

    private static readonly TimeSpan longestRun = TimeSpan.FromMinutes(2);

    [Fact]
    public async Task ChangeSettings_Should_GiveTheSessionAModeAndLimitsOfItsOwn_FromTheNextRunOn()
    {
        await using SessionHost host = new();
        var session = host.Open(new() { Workspace = Workspace, Settings = priced() });
        var before = await runAsync(session);

        session.OwnSettings.Should().BeEmpty();
        session.ReadConfiguration().Permissions.Mode.Should().Be(PermissionMode.ReadOnly);

        session.ChangeSettings(parse("""{ "permissions": { "mode": "automatic" }, "limits": { "maxCost": 0.5 } }"""));

        var configuration = session.ReadConfiguration();
        var after = await runAsync(session);

        // What the session has of its own replaces the same settings of its host, and only these.
        configuration.Permissions.Mode.Should().Be(PermissionMode.Automatic);
        configuration.Limits.MaxCost.Should().Be(0.5m);
        configuration.Limits.MaxToolCalls.Should().Be(50);
        after.Configuration.Permissions.Mode.Should().Be(PermissionMode.Automatic);
        after.Configuration.Limits.MaxCost.Should().Be(0.5m);
        before.Configuration.Permissions.Mode.Should().Be(PermissionMode.ReadOnly);
        before.Configuration.Limits.MaxCost.Should().BeNull();

        // The audit log says what the session had of its own when a run started.
        AuditEntries().Where(entry => entry.GetProperty("kind").GetString() == "session.run.started").Select(entry => entry.GetProperty("data").GetRawText())
            .Should().Equal(
                """{"session":"session-1","task":"Coding","identifier":"","client":"tests"}""",
                """{"session":"session-1","task":"Coding","identifier":"","client":"tests","settings":{"permissions":{"mode":"automatic"},"limits":{"maxCost":0.5}}}""");

        // An empty object gives the session the settings of its host again.
        session.ChangeSettings([]);

        session.OwnSettings.Should().BeEmpty();
        session.ReadConfiguration().Permissions.Mode.Should().Be(PermissionMode.ReadOnly);
    }

    [Theory]
    [InlineData("""{ "model": "another" }""", "A session has a permission mode and limits of its own, but not 'model'.")]
    [InlineData("""{ "permissions": { "mode": "default", "rules": [] } }""", "A session has a permission mode and limits of its own, but not 'permissions.rules'.")]
    [InlineData("""{ "limits": { "maxToolCalls": 0 } }""", "The configuration of the agent is not valid*")]
    [InlineData("""{ "limits": { "maxCall": 1 } }""", "The configuration of the agent is not valid*settings of the host: $.limits.maxCall: no value is allowed here.*")]
    public async Task ChangeSettings_Should_RefuseWhatCannotBeUsed_AndWhatASessionSharesWithItsHost(string json, string expected)
    {
        await using SessionHost host = new();
        var session = host.Open(new() { Workspace = Workspace, Settings = priced() });

        session.ChangeSettings(parse("""{ "limits": { "maxToolCalls": 7 } }"""));

        var act = () => session.ChangeSettings(parse(json));

        act.Should().Throw<HostingException>().WithMessage(expected).Which.Problem.Should().Be(HostingProblem.Invalid);
        session.OwnSettings.ToJsonString().Should().Be("""{"limits":{"maxToolCalls":7}}""", "what is refused changes nothing");
    }

    [Fact]
    public async Task ChangeSettings_Should_RefuseACostLimit_WhenThePriceOfTheModelIsNotKnown()
    {
        await using SessionHost host = new();
        var session = host.Open(new() { Workspace = Workspace, Settings = ReadOnlySettings() });

        var act = () => session.ChangeSettings(parse("""{ "limits": { "maxCost": 1 } }"""));

        act.Should().Throw<HostingException>()
            .WithMessage("A cost limit needs the price of the model 'scripted', because a cost that is not known cannot be limited.");
    }

    [Fact]
    public async Task OwnSettings_Should_BeCopies()
    {
        await using SessionHost host = new();
        var session = host.Open(new() { Workspace = Workspace, Settings = priced() });
        var given = parse("""{ "limits": { "maxToolCalls": 7 } }""");

        session.ChangeSettings(given);
        given["limits"]!["maxToolCalls"] = 1;
        session.OwnSettings["limits"]!["maxToolCalls"] = 2;

        session.OwnSettings.ToJsonString().Should().Be("""{"limits":{"maxToolCalls":7}}""");
        session.ReadConfiguration().Limits.MaxToolCalls.Should().Be(7);
    }

    [Fact]
    public async Task ReadConfiguration_Should_SayWhyTheSettingsCannotBeUsed()
    {
        await using SessionHost host = new();
        var session = host.Open(new() { Workspace = Workspace, Settings = SettingsOf("""{ "maxIterations": 0 }""") });

        var reading = () => session.ReadConfiguration();
        var changing = () => session.ChangeSettings(null!);

        reading.Should().Throw<HostingException>().WithMessage("The configuration of the agent is not valid*").WithInnerException<ConfigurationException>();
        changing.Should().Throw<ArgumentNullException>();
    }

    private static JsonObject parse(string json) => JsonNode.Parse(json)!.AsObject();

    private SessionSettings priced() =>
        SettingsOf($$"""
            {
              "model": "scripted",
              "permissions": { "mode": "readOnly" },
              "limits": { "maxToolCalls": 50 },
              "pricing": { "models": { "scripted": { "inputPerMillionTokens": 1, "outputPerMillionTokens": 2 } } },
              "audit": { "directory": {{JsonSerializer.Serialize(AuditDirectory)}} }
            }
            """);

    private static async Task<SessionRun> runAsync(Session session)
    {
        var run = session.Start(SessionTask.Coding("What does the sample do?"), new ScriptedModel(answer), client);

        await run.Completion.WaitAsync(longestRun, Token);

        return run;
    }
}
