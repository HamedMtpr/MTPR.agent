using System.Net;
using System.Text.Json.Nodes;
using MTPR.Agent.Client;
using MTPR.Agent.Service.Tests.TestDoubles;

namespace MTPR.Agent.Service.Tests;

public sealed class SettingsTests : ServiceTest
{
    [Fact]
    public async Task Settings_Should_ShowTheFiles_AndTheSettingsInEffect()
    {
        var actual = await Client.GetSettingsAsync(Token);

        actual.Files.Should().Equal(SettingsFile);
        actual.Changes.Should().BeEmpty();
        actual.Effective!["model"]!.GetValue<string>().Should().Be("scripted");
        actual.Effective["audit"]!["directory"]!.GetValue<string>().Should().Be(Path.Combine(DataDirectory, "audit"));
        actual.Problem.Should().BeNull();
    }

    [Fact]
    public async Task ChangeSettings_Should_ReplaceTheChangesBefore_AndOutliveTheService()
    {
        var changed = await Client.ChangeSettingsAsync(new JsonObject { ["model"] = "changed" }, Token);

        changed.Changes.ToJsonString().Should().Be("""{"model":"changed"}""");
        changed.Effective!["model"]!.GetValue<string>().Should().Be("changed");
        (await Client.GetServiceAsync(Token)).Model.Should().Be("changed");

        var replaced = await Client.ChangeSettingsAsync(new JsonObject { ["maxIterations"] = 3 }, Token);

        replaced.Changes.ToJsonString().Should().Be("""{"maxIterations":3}""");
        replaced.Effective!["model"]!.GetValue<string>().Should().Be("scripted");

        // The changes lie in the data directory, so a service that starts with it again has them.
        await Host.DisposeAsync();

        var again = ClientOf(await StartAsync(OptionsOf()));

        (await again.GetSettingsAsync(Token)).Changes.ToJsonString().Should().Be("""{"maxIterations":3}""");
    }

    [Fact]
    public async Task ChangeSettings_Should_TakeEffectForTheNextRun()
    {
        await AskBeforeReadingAsync(Client);
        Models.Enqueue(new ScriptedModel(ScriptedModel.ToolCall("read_file", """{"path":"README.md"}"""), Answer));

        var session = await OpenAsync();

        await Client.StartRunAsync(session.Id, TaskRequest.Coding("Read the README."), Token);

        (await FirstAsync(session.Id, ServiceEventTypes.ApprovalRequested)).Approval!.Action.Should().Be("read_file");
    }

    [Fact]
    public async Task ChangeSettings_Should_RefuseChangesThatTheAgentRefuses_AndKeepTheChangesBefore()
    {
        await Client.ChangeSettingsAsync(new JsonObject { ["maxIterations"] = 3 }, Token);

        var act = () => Client.ChangeSettingsAsync(new JsonObject { ["maxIterations"] = 0 }, Token);

        var refused = (await act.Should().ThrowAsync<AgentServiceException>()).Which;

        refused.Status.Should().Be(HttpStatusCode.BadRequest);
        refused.Message.Should().StartWith("The configuration of the agent is not valid.");
        (await Client.GetSettingsAsync(Token)).Changes.ToJsonString().Should().Be("""{"maxIterations":3}""");
        Directory.EnumerateFiles(DataDirectory, "*.proposed").Should().BeEmpty();
    }

    [Fact]
    public async Task ChangeSettings_Should_NeedChanges()
    {
        var act = () => Client.ChangeSettingsAsync(null!, Token);

        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact]
    public async Task Settings_Should_SayWhyTheyCannotBeUsed_AndNoRunShouldStartWithThem()
    {
        var invalid = Path.Combine(Root, "invalid.json");

        await File.WriteAllTextAsync(invalid, """{ "maxIterations": 0 }""", Token);

        var client = ClientOf(await StartAsync(OptionsOf("invalid") with { SettingsFiles = [SettingsFile, invalid] }));
        var settings = await client.GetSettingsAsync(Token);

        settings.Files.Should().Equal(SettingsFile, invalid);
        settings.Effective.Should().BeNull();
        settings.Problem.Should().StartWith("The configuration of the agent is not valid.");
        (await client.GetServiceAsync(Token)).Model.Should().BeNull();

        Models.Enqueue(new ScriptedModel(Answer));

        var session = await client.OpenSessionAsync(new(Workspace), Token);
        var start = () => client.StartRunAsync(session.Id, TaskRequest.Coding("Greet Ada."), Token);

        var refused = (await start.Should().ThrowAsync<AgentServiceException>()).Which;

        refused.Status.Should().Be(HttpStatusCode.BadRequest);
        refused.Message.Should().StartWith("The configuration of the agent is not valid.");
    }
}
