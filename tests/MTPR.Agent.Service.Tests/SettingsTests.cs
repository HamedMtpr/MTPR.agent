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
    public async Task UpdateSettings_Should_ChangeSingleSettings_AndTakeChangesBack()
    {
        await Client.ChangeSettingsAsync(objectOf("""{ "model": "changed", "maxIterations": 3 }"""), Token);

        var updated = await Client.UpdateSettingsAsync(objectOf("""{ "maxIterations": 4, "limits": { "maxToolCalls": 7 } }"""), Token);

        updated.Changes.ToJsonString().Should().Be("""{"model":"changed","maxIterations":4,"limits":{"maxToolCalls":7}}""");
        updated.Effective!["model"]!.GetValue<string>().Should().Be("changed");
        updated.Effective["limits"]!["maxToolCalls"]!.GetValue<int>().Should().Be(7);

        // What is taken back is a setting of the files again.
        var takenBack = await Client.UpdateSettingsAsync(objectOf("""{ "model": null, "limits": { "maxToolCalls": null } }"""), Token);

        takenBack.Changes.ToJsonString().Should().Be("""{"maxIterations":4}""");
        takenBack.Effective!["model"]!.GetValue<string>().Should().Be("scripted");
        (await Client.GetSettingsAsync(Token)).Changes.ToJsonString().Should().Be("""{"maxIterations":4}""");
    }

    [Fact]
    public async Task UpdateSettings_Should_RefuseChangesThatTheAgentRefuses_AndKeepTheChangesBefore()
    {
        await Client.ChangeSettingsAsync(new JsonObject { ["maxIterations"] = 3 }, Token);

        var act = () => Client.UpdateSettingsAsync(objectOf("""{ "model": "changed", "limits": { "maxToolCalls": 0 } }"""), Token);

        var refused = (await act.Should().ThrowAsync<AgentServiceException>()).Which;

        refused.Status.Should().Be(HttpStatusCode.BadRequest);
        refused.Message.Should().StartWith("The configuration of the agent is not valid.");
        (await Client.GetSettingsAsync(Token)).Changes.ToJsonString().Should().Be("""{"maxIterations":3}""");
        Directory.EnumerateFiles(DataDirectory, "*.proposed").Should().BeEmpty();
    }

    [Fact]
    public async Task Settings_Should_SayWhyTheChangesCannotBeWritten_AndKeepTheChangesBefore()
    {
        await Client.ChangeSettingsAsync(new JsonObject { ["maxIterations"] = 3 }, Token);

        var file = Path.Combine(DataDirectory, "settings.json");
        var before = await File.ReadAllTextAsync(file, Token);
        var updating = () => Client.UpdateSettingsAsync(new() { ["model"] = "changed" }, Token);
        Func<Task>[] changes = [() => Client.ChangeSettingsAsync(new() { ["maxIterations"] = 4 }, Token), updating];

        // Another program holds the file that the service writes first, so the service cannot write it, as on a disk that is full.
        using (FileStream held = new(file + ".proposed", FileMode.Create, FileAccess.ReadWrite, FileShare.None))
        {
            foreach (var change in changes)
            {
                await shouldRefuseAsync(change, $"The agent service cannot write '{file}'. ?*");
            }
        }

        (await Client.GetSettingsAsync(Token)).Changes.ToJsonString().Should().Be("""{"maxIterations":3}""");
        (await File.ReadAllTextAsync(file, Token)).Should().Be(before);
        (await updating()).Changes.ToJsonString().Should().Be("""{"maxIterations":3,"model":"changed"}""");
    }

    [Theory]
    [InlineData("")]
    [InlineData("""{ "model": """)]
    [InlineData("""[ "model" ]""")]
    [InlineData("""{ "model": "first", "model": "second" }""")]
    public async Task Settings_Should_SayWhyTheChangesCannotBeRead_AndLeaveThem_UntilAClientReplacesThem(string damaged)
    {
        var file = Path.Combine(DataDirectory, "settings.json");

        await File.WriteAllTextAsync(file, damaged, Token);

        foreach (var request in readings())
        {
            await shouldRefuseAsync(request, $"The agent service cannot read '{file}'. ?*");
        }

        (await File.ReadAllTextAsync(file, Token)).Should().Be(damaged);
        (await Client.ChangeSettingsAsync(new() { ["model"] = "changed" }, Token)).Effective!["model"]!.GetValue<string>().Should().Be("changed");
        (await Client.GetSettingsAsync(Token)).Changes.ToJsonString().Should().Be("""{"model":"changed"}""");
    }

    [Fact]
    public async Task Settings_Should_SayWhyTheChangesCannotBeRead_WhenTheirFileCannotBeOpened()
    {
        var file = Path.Combine(DataDirectory, "settings.json");

        // Another program holds the file.
        using (FileStream held = new(file, FileMode.Create, FileAccess.ReadWrite, FileShare.None))
        {
            foreach (var request in readings())
            {
                await shouldRefuseAsync(request, $"The agent service cannot read '{file}'. ?*");
            }
        }

        // Something that is no file has its name.
        File.Delete(file);
        Directory.CreateDirectory(file);

        foreach (var request in readings())
        {
            await shouldRefuseAsync(request, $"The agent service cannot read '{file}'. ?*");
        }

        // Without the file no client changed anything.
        Directory.Delete(file);

        (await Client.GetSettingsAsync(Token)).Changes.Should().BeEmpty();
    }

    [Fact]
    public async Task UpdateSettings_Should_KeepWhatEveryClientChanged_WhenTheyChangeAtOnce()
    {
        string[] names = ["maxModelCalls", "maxToolCalls", "maxTotalTokens", "maxDurationSeconds"];

        await Task.WhenAll(names.Select(changeAsync));

        var actual = (await Client.GetSettingsAsync(Token)).Changes["limits"]!.AsObject();

        actual.Select(limit => limit.Key).Should().BeEquivalentTo(names);
        actual.Select(limit => limit.Value!.GetValue<int>()).Should().AllBeEquivalentTo(20);

        async Task changeAsync(string name)
        {
            var client = ClientOf(Host, name);

            for (var value = 1; value <= 20; value++)
            {
                await client.UpdateSettingsAsync(new() { ["limits"] = new JsonObject { [name] = value } }, Token);
            }
        }
    }

    [Fact]
    public async Task Settings_Should_KeepNamesThatDifferOnlyInTheCaseOfTheirLetters()
    {
        const string models = """{"Scripted":{"inputPerMillionTokens":1,"outputPerMillionTokens":2},"scripted":{"inputPerMillionTokens":3,"outputPerMillionTokens":4}}""";

        var changed = await Client.ChangeSettingsAsync(objectOf("""{"pricing":{"models":""" + models + "}}"), Token);
        var updated = await Client.UpdateSettingsAsync(objectOf("""{"pricing":{"models":{"SCRIPTED":{"inputPerMillionTokens":5,"outputPerMillionTokens":6}}}}"""), Token);

        changed.Changes["pricing"]!["models"]!.ToJsonString().Should().Be(models);
        updated.Changes["pricing"]!["models"]!.AsObject().Select(model => model.Key).Should().Equal("Scripted", "scripted", "SCRIPTED");
        updated.Effective!["pricing"]!["models"]!.AsObject().Select(model => model.Key).Should().Equal("Scripted", "scripted", "SCRIPTED");
    }

    [Fact]
    public async Task Settings_Should_NeedChanges()
    {
        var replacing = () => Client.ChangeSettingsAsync(null!, Token);
        var updating = () => Client.UpdateSettingsAsync(null!, Token);

        await replacing.Should().ThrowAsync<ArgumentNullException>();
        await updating.Should().ThrowAsync<ArgumentNullException>();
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

    [Fact]
    public async Task Settings_Should_SayThatTheCostCannotBeLimited_UntilTheModelHasAPrice()
    {
        const string problem = "A cost limit needs the price of the model 'scripted', because a cost that is not known cannot be limited.";

        var limited = await Client.UpdateSettingsAsync(objectOf("""{ "limits": { "maxCost": 1 } }"""), Token);

        // Every setting can be used, so they are in effect. Only a run could not keep the limit.
        limited.Problem.Should().Be(problem);
        limited.Effective!["limits"]!["maxCost"]!.GetValue<int>().Should().Be(1);
        (await Client.GetSettingsAsync(Token)).Problem.Should().Be(problem);
        (await Client.GetServiceAsync(Token)).Model.Should().Be("scripted");

        Models.Enqueue(new ScriptedModel(Answer));

        var session = await OpenAsync();
        var start = () => Client.StartRunAsync(session.Id, TaskRequest.Coding("Greet Ada."), Token);

        (await start.Should().ThrowAsync<AgentServiceException>()).WithMessage(problem + "*").Which.Status.Should().Be(HttpStatusCode.BadRequest);

        var priced = await Client.UpdateSettingsAsync(
            objectOf("""{ "pricing": { "models": { "scripted": { "inputPerMillionTokens": 1, "outputPerMillionTokens": 2 } } } }"""),
            Token);

        priced.Problem.Should().BeNull();
        priced.Effective!["limits"]!["maxCost"]!.GetValue<int>().Should().Be(1);

        Models.Enqueue(new ScriptedModel(Answer));

        (await start()).Id.Should().Be("run-1");
        (await EventsUntilEndAsync(session.Id))[^1].Result!.Status.Should().Be("succeeded");
    }

    private static JsonObject objectOf(string json) => JsonNode.Parse(json)!.AsObject();

    // The status tells a client that nothing is changed.
    private static async Task shouldRefuseAsync(Func<Task> request, string message) =>
        (await request.Should().ThrowAsync<AgentServiceException>()).WithMessage(message).Which.Status.Should().Be(HttpStatusCode.BadRequest);

    /// <returns>The requests for which the service reads what its clients changed before.</returns>
    private Func<Task>[] readings() => [() => Client.GetSettingsAsync(Token), () => Client.UpdateSettingsAsync(new() { ["model"] = "changed" }, Token)];
}
