using System.Net;
using System.Text.Json.Nodes;
using MTPR.Agent.Client;
using MTPR.Agent.Service.Tests.TestDoubles;

namespace MTPR.Agent.Service.Tests;

public sealed class SessionSettingsTests : ServiceTest
{
    [Fact]
    public async Task Settings_Should_BeThoseOfTheService_UntilASessionHasSomeOfItsOwn()
    {
        var session = await OpenAsync();
        var shared = await Client.GetSessionSettingsAsync(session.Id, Token);

        shared.Files.Should().Equal(SettingsFile);
        shared.Changes.Should().BeEmpty();
        shared.Problem.Should().BeNull();
        modeOf(shared).Should().Be("readOnly");

        var own = await Client.ChangeSessionSettingsAsync(session.Id, objectOf("""{ "permissions": { "mode": "automatic" }, "limits": { "maxModelCalls": 7 } }"""), Token);

        own.Changes.ToJsonString().Should().Be("""{"permissions":{"mode":"automatic"},"limits":{"maxModelCalls":7}}""");
        own.Files.Should().Equal(SettingsFile);
        modeOf(own).Should().Be("automatic");
        own.Effective!["limits"]!["maxModelCalls"]!.GetValue<int>().Should().Be(7);
        (await Client.GetSessionSettingsAsync(session.Id, Token)).Should().BeEquivalentTo(own, options => options.Excluding(settings => settings.Changes).Excluding(settings => settings.Effective));

        // The settings of the service, and with them those of every other session, stay what they are.
        modeOf(await Client.GetSettingsAsync(Token)).Should().Be("readOnly");
        (await Client.GetSettingsAsync(Token)).Changes.Should().BeEmpty();

        var again = await Client.ChangeSessionSettingsAsync(session.Id, [], Token);

        again.Changes.Should().BeEmpty();
        modeOf(again).Should().Be("readOnly");
    }

    [Fact]
    public async Task Settings_Should_TakeEffectWithTheNextRunOfTheirSession()
    {
        ScriptedModel model = new(ScriptedModel.ToolCall("write_file", """{"path":"notes.md","content":"# Notes\n"}"""), Answer, Answer);

        Models.Enqueue(model);
        Models.Enqueue(model);

        var session = await OpenAsync();

        await Client.ChangeSessionSettingsAsync(session.Id, objectOf("""{ "permissions": { "mode": "default" } }"""), Token);

        var run = await Client.StartRunAsync(session.Id, TaskRequest.Message("Write notes."), Token);
        var asked = await FirstAsync(session.Id, ServiceEventTypes.ApprovalRequested);

        // The settings can change while a run works. That run goes on with the settings that it started with.
        await Client.ChangeSessionSettingsAsync(session.Id, objectOf("""{ "limits": { "maxModelCalls": 1 } }"""), Token);
        await Client.AnswerAsync(session.Id, run.Id, asked.Approval!.Id, approved: false, Token);

        var first = await EventsUntilEndAsync(session.Id);

        first[^1].Result!.Status.Should().Be("succeeded");
        first[^1].Result!.Usage!.ModelCalls.Should().Be(2);
        AuditEntries().Single(entry => entry.GetProperty("kind").GetString() == "session.run.started")
            .GetProperty("data").GetProperty("settings").GetRawText().Should().Be("""{"permissions":{"mode":"default"}}""");
    }

    [Fact]
    public async Task ChangeSettings_Should_RefuseWhatASessionCannotHaveOfItsOwn_AndKeepTheChangesBefore()
    {
        var session = await OpenAsync();

        await Client.ChangeSessionSettingsAsync(session.Id, objectOf("""{ "limits": { "maxToolCalls": 3 } }"""), Token);

        var model = () => Client.ChangeSessionSettingsAsync(session.Id, objectOf("""{ "model": "another" }"""), Token);
        var unknown = () => Client.ChangeSessionSettingsAsync(session.Id, objectOf("""{ "permissions": { "mode": "careless" } }"""), Token);
        var gone = () => Client.ChangeSessionSettingsAsync("session-9", [], Token);
        var missing = () => Client.ChangeSessionSettingsAsync(session.Id, null!, Token);

        (await model.Should().ThrowAsync<AgentServiceException>()).WithMessage("A session has a permission mode and limits of its own, but not 'model'.")
            .Which.Status.Should().Be(HttpStatusCode.BadRequest);
        (await unknown.Should().ThrowAsync<AgentServiceException>()).Which.Status.Should().Be(HttpStatusCode.BadRequest);
        (await gone.Should().ThrowAsync<AgentServiceException>()).WithMessage("The agent service has no open session 'session-9'.")
            .Which.Status.Should().Be(HttpStatusCode.NotFound);
        await missing.Should().ThrowAsync<ArgumentNullException>();
        (await Client.GetSessionSettingsAsync(session.Id, Token)).Changes.ToJsonString().Should().Be("""{"limits":{"maxToolCalls":3}}""");
    }

    [Fact]
    public async Task UpdateSettings_Should_ChangeSingleSettingsOfASession()
    {
        var session = await OpenAsync();

        await Client.ChangeSessionSettingsAsync(session.Id, objectOf("""{ "permissions": { "mode": "automatic" }, "limits": { "maxModelCalls": 7 } }"""), Token);

        var changed = await Client.UpdateSessionSettingsAsync(session.Id, objectOf("""{ "limits": { "maxToolCalls": 9 } }"""), Token);

        changed.Changes.ToJsonString().Should().Be("""{"permissions":{"mode":"automatic"},"limits":{"maxModelCalls":7,"maxToolCalls":9}}""");
        changed.Effective!["limits"]!["maxToolCalls"]!.GetValue<int>().Should().Be(9);
        modeOf(changed).Should().Be("automatic");

        var removed = await Client.UpdateSessionSettingsAsync(session.Id, objectOf("""{ "permissions": { "mode": null }, "limits": { "maxModelCalls": null } }"""), Token);

        removed.Changes.ToJsonString().Should().Be("""{"limits":{"maxToolCalls":9}}""");
        modeOf(removed).Should().Be("readOnly");
        (await Client.GetSettingsAsync(Token)).Changes.Should().BeEmpty("the settings of the service stay what they are");
    }

    [Fact]
    public async Task UpdateSettings_Should_RefuseWhatASessionCannotHaveOfItsOwn_AndKeepTheChangesBefore()
    {
        var session = await OpenAsync();

        await Client.ChangeSessionSettingsAsync(session.Id, objectOf("""{ "limits": { "maxToolCalls": 3 } }"""), Token);

        var model = () => Client.UpdateSessionSettingsAsync(session.Id, objectOf("""{ "model": "another" }"""), Token);
        var unknown = () => Client.UpdateSessionSettingsAsync(session.Id, objectOf("""{ "permissions": { "mode": "careless" } }"""), Token);
        var gone = () => Client.UpdateSessionSettingsAsync("session-9", [], Token);
        var missing = () => Client.UpdateSessionSettingsAsync(session.Id, null!, Token);

        (await model.Should().ThrowAsync<AgentServiceException>()).WithMessage("A session has a permission mode and limits of its own, but not 'model'.")
            .Which.Status.Should().Be(HttpStatusCode.BadRequest);
        (await unknown.Should().ThrowAsync<AgentServiceException>()).Which.Status.Should().Be(HttpStatusCode.BadRequest);
        (await gone.Should().ThrowAsync<AgentServiceException>()).WithMessage("The agent service has no open session 'session-9'.")
            .Which.Status.Should().Be(HttpStatusCode.NotFound);
        await missing.Should().ThrowAsync<ArgumentNullException>();
        (await Client.GetSessionSettingsAsync(session.Id, Token)).Changes.ToJsonString().Should().Be("""{"limits":{"maxToolCalls":3}}""");
    }

    [Fact]
    public async Task UpdateSettings_Should_KeepWhatEveryClientChanged_WhenTheyChangeAtOnce()
    {
        string[] names = ["maxModelCalls", "maxToolCalls", "maxTotalTokens", "maxDurationSeconds"];
        var session = await OpenAsync();

        await Task.WhenAll(names.Select(changeAsync));

        var actual = (await Client.GetSessionSettingsAsync(session.Id, Token)).Changes["limits"]!.AsObject();

        actual.Select(limit => limit.Key).Should().BeEquivalentTo(names);
        actual.Select(limit => limit.Value!.GetValue<int>()).Should().AllBeEquivalentTo(20);

        async Task changeAsync(string name)
        {
            var client = ClientOf(Host, name);

            for (var value = 1; value <= 20; value++)
            {
                await client.UpdateSessionSettingsAsync(session.Id, new() { ["limits"] = new JsonObject { [name] = value } }, Token);
            }
        }
    }

    [Fact]
    public async Task Settings_Should_SayWhyTheyCannotBeUsed()
    {
        var session = await OpenAsync();

        await Client.ChangeSessionSettingsAsync(session.Id, objectOf("""{ "limits": { "maxToolCalls": 3 } }"""), Token);
        await File.WriteAllTextAsync(SettingsFile, """{ "maxIterations": 0 }""", Token);

        var actual = await Client.GetSessionSettingsAsync(session.Id, Token);

        actual.Effective.Should().BeNull();
        actual.Problem.Should().StartWith("The configuration of the agent is not valid.");
        actual.Changes.ToJsonString().Should().Be("""{"limits":{"maxToolCalls":3}}""");
    }

    [Fact]
    public async Task Settings_Should_SayThatTheCostCannotBeLimited_WhenTheModelHasNoPriceAnyMore_AndTakeOtherChanges()
    {
        const string problem = "A cost limit needs the price of the model 'another', because a cost that is not known cannot be limited.";

        var session = await OpenAsync();

        await Client.ChangeSettingsAsync(objectOf("""{ "pricing": { "models": { "scripted": { "inputPerMillionTokens": 1, "outputPerMillionTokens": 2 } } } }"""), Token);

        (await Client.UpdateSessionSettingsAsync(session.Id, objectOf("""{ "limits": { "maxCost": 0.5 } }"""), Token)).Problem.Should().BeNull();

        // The settings of the service name a model whose price nobody entered.
        await Client.UpdateSettingsAsync(objectOf("""{ "model": "another" }"""), Token);

        var actual = await Client.GetSessionSettingsAsync(session.Id, Token);

        actual.Problem.Should().Be(problem);
        actual.Effective!["limits"]!["maxCost"]!.GetValue<decimal>().Should().Be(0.5m);
        (await Client.GetSettingsAsync(Token)).Problem.Should().BeNull("the service limits nothing");

        var changed = await Client.UpdateSessionSettingsAsync(session.Id, objectOf("""{ "permissions": { "mode": "automatic" } }"""), Token);

        changed.Changes.ToJsonString().Should().Be("""{"limits":{"maxCost":0.5},"permissions":{"mode":"automatic"}}""");
        changed.Problem.Should().Be(problem);
        modeOf(changed).Should().Be("automatic");

        var unlimited = await Client.UpdateSessionSettingsAsync(session.Id, objectOf("""{ "limits": { "maxCost": null } }"""), Token);

        unlimited.Changes.ToJsonString().Should().Be("""{"permissions":{"mode":"automatic"}}""");
        unlimited.Problem.Should().BeNull();
    }

    [Fact]
    public async Task Settings_Should_BeReadWhole_WhileAClientChangesThoseOfTheService()
    {
        var session = await OpenAsync();

        // Every reader holds the file of the changes open for a moment, and Windows lets no other file take its place meanwhile.
        await Task.WhenAll(readAsync(), readAsync(), readAsync(), changeAsync());

        async Task readAsync()
        {
            for (var reading = 0; reading < 100; reading++)
            {
                (await Client.GetSessionSettingsAsync(session.Id, Token)).Problem.Should().BeNull();
            }
        }

        async Task changeAsync()
        {
            for (var change = 1; change <= 50; change++)
            {
                (await Client.ChangeSettingsAsync(new JsonObject { ["maxIterations"] = change }, Token)).Problem.Should().BeNull();
            }
        }
    }

    private static JsonObject objectOf(string json) => JsonNode.Parse(json)!.AsObject();

    private static string modeOf(SettingsInfo settings) => settings.Effective!["permissions"]!["mode"]!.GetValue<string>();
}
