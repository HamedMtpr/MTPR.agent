using MTPR.Agent.Cli.CommandLine;
using MTPR.Agent.Cli.Tests.TestDoubles;
using MTPR.Agent.Client;

namespace MTPR.Agent.Cli.Tests;

public sealed class ServiceCommandTests : CliTest
{
    [Fact]
    public async Task Sessions_Should_ShowTheOpenSessions_AndTheirRuns()
    {
        (await CliAsync(["sessions"])).Output.Should().Be("The agent service has no open session." + Environment.NewLine);

        Models.Enqueue(new ScriptedModel(Answer));
        Models.Enqueue(new ScriptedModel());
        Models.Enqueue(new ScriptedModel(ScriptedModel.Forever));

        var first = await Other.OpenSessionAsync(new(Workspace, Checkpoints: Path.Combine(Root, "checkpoints")), Token);

        await Other.StartRunAsync(first.Id, TaskRequest.Coding("What does the sample do?"), Token);
        await untilIdleAsync(first.Id);
        await Other.StartRunAsync(first.Id, TaskRequest.Continuation("missing"), Token);
        await untilIdleAsync(first.Id);

        var other = Directory.CreateDirectory(Path.Combine(Root, "other")).FullName;
        var second = await Other.OpenSessionAsync(new(other), Token);

        await Other.StartRunAsync(second.Id, TaskRequest.Coding("Greet Ada."), Token);

        var actual = await CliAsync(["sessions"]);
        var lines = actual.Output.ReplaceLineEndings("\n").Split('\n');

        actual.ExitCode.Should().Be(CliCommandLine.Succeeded);
        lines[0].Should().Be($"session-1  {Workspace}");
        lines[1].Should().StartWith("  run-1  succeeded  started ").And.EndWith(" by desktop  coding: What does the sample do?");
        lines[2].Should().StartWith("  run-2  failed  started ").And.EndWith(" by desktop  continuation of 'missing'");
        lines[3].Should().Be($"session-2  {other}");
        lines[4].Should().StartWith("  run-1  running  started ").And.EndWith(" by desktop  coding: Greet Ada.");
    }

    [Fact]
    public async Task Close_Should_CloseASession()
    {
        await Other.OpenSessionAsync(new(Workspace), Token);

        var closed = await CliAsync(["close", "session-1"]);
        var again = await CliAsync(["close", "session-1"]);

        closed.ExitCode.Should().Be(CliCommandLine.Succeeded);
        closed.Output.Should().Be("The session session-1 is closed." + Environment.NewLine);
        again.ExitCode.Should().Be(CliCommandLine.Failed);
        again.Error.Should().Be("The agent service has no open session 'session-1'." + Environment.NewLine);
    }

    [Fact]
    public async Task Close_Should_StopTheRunThatWorksInTheSession()
    {
        Models.Enqueue(new ScriptedModel(ScriptedModel.Forever));

        var session = await Other.OpenSessionAsync(new(Workspace), Token);

        await Other.StartRunAsync(session.Id, TaskRequest.Coding("Greet Ada."), Token);

        // The other client follows the run already, so it sees how the run ends.
        await using var events = Other.FollowAsync(session.Id, 0, Token).GetAsyncEnumerator(Token);

        (await events.MoveNextAsync()).Should().BeTrue();

        // The user names the session that is to be closed, so it is closed although somebody works in it.
        var closed = await CliAsync(["close", session.Id]);
        var last = events.Current;

        while (await events.MoveNextAsync())
        {
            last = events.Current;
        }

        closed.ExitCode.Should().Be(CliCommandLine.Succeeded, closed.Error);
        last.Result!.Status.Should().Be("cancelled");
        (await Other.GetSessionsAsync(Token)).Should().BeEmpty();
    }

    [Fact]
    public async Task Settings_Should_ShowTheSettings_AndChangeThem()
    {
        var shown = await CliAsync(["settings"]);
        var file = Path.Combine(Root, "changes.json");

        await File.WriteAllTextAsync(file, """{ "maxIterations": 3 }""", Token);

        var changed = await CliAsync(["settings", "--change", "../changes.json"]);

        shown.ExitCode.Should().Be(CliCommandLine.Succeeded);
        shown.Output.Should().Contain("\"files\": [").And.Contain("\"model\": \"scripted\"");
        changed.ExitCode.Should().Be(CliCommandLine.Succeeded);
        changed.Output.Should().Contain("\"maxIterations\": 3");
        (await Other.GetSettingsAsync(Token)).Changes.ToJsonString().Should().Be("""{"maxIterations":3}""");
    }

    [Fact]
    public async Task Settings_Should_ShowAndChangeWhatASessionHasOfItsOwn()
    {
        var session = await Other.OpenSessionAsync(new(Workspace), Token);
        var file = Path.Combine(Root, "session.json");

        await File.WriteAllTextAsync(file, """{ "permissions": { "mode": "automatic" }, "limits": { "maxModelCalls": 20 } }""", Token);

        var shown = await CliAsync(["settings", "--session", session.Id]);
        var changed = await CliAsync(["settings", "--session", session.Id, "--change", file]);

        shown.ExitCode.Should().Be(CliCommandLine.Succeeded, shown.Error);
        shown.Output.Should().Contain("\"mode\": \"readOnly\"").And.Contain("\"changes\": {}");
        changed.ExitCode.Should().Be(CliCommandLine.Succeeded, changed.Error);
        changed.Output.Should().Contain("\"mode\": \"automatic\"").And.Contain("\"maxModelCalls\": 20");
        (await Other.GetSessionSettingsAsync(session.Id, Token)).Changes.ToJsonString()
            .Should().Be("""{"permissions":{"mode":"automatic"},"limits":{"maxModelCalls":20}}""");
        (await Other.GetSettingsAsync(Token)).Changes.ToJsonString().Should().Be("{}");
    }

    [Fact]
    public async Task Settings_Should_RefuseASessionThatIsNotOpen()
    {
        var actual = await CliAsync(["settings", "--session", "session-9"]);

        actual.ExitCode.Should().Be(CliCommandLine.Failed);
        actual.Error.Should().Be("The agent service has no open session 'session-9'." + Environment.NewLine);
    }

    [Theory]
    [InlineData("missing.json", null, "The file '*missing.json' cannot be read. *")]
    [InlineData("list.json", "[]", "The file '*list.json' holds no settings: its JSON is not an object.")]
    [InlineData("text.json", "not json", "The file '*text.json' holds no settings: it is not JSON. *")]
    [InlineData("invalid.json", """{ "maxIterations": 0 }""", "The configuration of the agent is not valid.*")]
    public async Task Settings_Should_RefuseChangesThatCannotBeUsed(string name, string? content, string message)
    {
        var file = Path.Combine(Root, name);

        if (content is not null)
        {
            await File.WriteAllTextAsync(file, content, Token);
        }

        var actual = await CliAsync(["settings", "--change", file]);

        actual.ExitCode.Should().Be(CliCommandLine.Failed);
        actual.Error.TrimEnd().Should().Match(message);
    }

    [Fact]
    public async Task Status_Should_ShowWhatTheServiceSaysAboutItself()
    {
        var actual = await CliAsync(["status"]);

        actual.ExitCode.Should().Be(CliCommandLine.Succeeded);
        actual.Output.Should().Contain("Agent service, protocol 1, agent ")
            .And.Contain("Provider: gapgpt at http://127.0.0.1:9/gapgpt/v1/, key not set")
            .And.Contain("Model: scripted")
            .And.Contain("Requests for approval: wait 600 s for an answer, and then count as denied")
            .And.Contain("Open sessions: 0");

        var invalid = Path.Combine(Root, "invalid.json");

        await File.WriteAllTextAsync(invalid, """{ "maxIterations": 0 }""", Token);
        await StartAsync(OptionsOf("other") with
        {
            SettingsFiles = [SettingsFile, invalid],
            Key = "sk-the-key-of-the-service",
            ApprovalTimeout = Timeout.InfiniteTimeSpan,
            EndpointFile = Path.Combine(Root, "other.json"),
        });

        var other = await CliAsync(["status", "--endpoint-file", Path.Combine(Root, "other.json")]);

        other.Output.Should().Contain("key set")
            .And.Contain("Model: none; the settings cannot be used, see the command settings")
            .And.Contain("Requests for approval: wait for an answer until their run stops");
    }

    [Fact]
    public async Task Stop_Should_AskTheServiceToStop()
    {
        var actual = await CliAsync(["stop"]);

        actual.ExitCode.Should().Be(CliCommandLine.Succeeded);
        actual.Output.Should().StartWith("The agent service stops.");
        await Host.StopRequested.WaitAsync(LongestRun, Token);
    }

    private async Task untilIdleAsync(string session)
    {
        while ((await Other.GetSessionAsync(session, Token)).ActiveRun is not null)
        {
            await Task.Delay(20, Token);
        }
    }
}
