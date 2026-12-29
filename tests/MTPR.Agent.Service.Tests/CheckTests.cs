using System.Text.Json;
using MTPR.Agent.Client;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Service.Tests.TestDoubles;

namespace MTPR.Agent.Service.Tests;

public sealed class CheckTests : ServiceTest
{
    private const string key = "sk-the-key-of-the-service";
    private const string anotherKey = "sk-another-key-for-the-provider";

    [Fact]
    public async Task Check_Should_SendOneShortRequestToTheModelOfTheSettings_AndSayThatItAnswered()
    {
        ScriptedModel model = new("ok");

        Models.Enqueue(model);

        var actual = await Client.CheckProviderAsync(Token);

        actual.Should().Be(new CheckInfo(true, "gapgpt", "http://127.0.0.1:9/gapgpt/v1/", "scripted", KeySet: false, actual.Seconds, "The model 'scripted' answered."));
        actual.Seconds.Should().BeGreaterThanOrEqualTo(0);

        var request = model.Requests.Should().ContainSingle().Which;

        request.Model.Should().Be("scripted");
        request.MaxOutputTokens.Should().Be(16);
        request.Tools.Should().BeEmpty();
        request.Messages.Should().Equal(new ChatMessage(ChatRole.User, "Reply with the word ok."));
    }

    [Fact]
    public async Task Check_Should_CallTheProviderThatARunWouldCall_WithItsKey()
    {
        await using var provider = await FakeProvider.StartAsync("ok");
        var client = ClientOf(await StartAsync(OptionsOf("called") with { Models = null }));

        await client.ChangeProviderAsync(new("openai-compatible", provider.Address.ToString(), Key: key), Token);

        var actual = await client.CheckProviderAsync(Token);

        actual.Succeeded.Should().BeTrue();
        actual.Provider.Should().Be("openai-compatible");
        actual.Address.Should().Be(provider.Address.ToString());
        actual.KeySet.Should().BeTrue();
        provider.Authorizations.Should().Equal("Bearer " + key);
        provider.Bodies.Should().ContainSingle().Which.Should().Contain("Reply with the word ok.").And.Contain("\"model\":\"scripted\"");
    }

    [Fact]
    public async Task Check_Should_SayWhatTheServiceOfTheProviderRefused_WithoutTheKey()
    {
        await using var provider = await FakeProvider.StartAsync(401, $$$"""{"error":{"message":"Incorrect API key provided: {{{key}}}."}}""");
        var client = ClientOf(await StartAsync(OptionsOf("refused") with { Models = null }));

        await client.ChangeProviderAsync(new("openai", provider.Address.ToString(), Key: key), Token);

        var actual = await client.CheckProviderAsync(Token);

        actual.Succeeded.Should().BeFalse();
        actual.Model.Should().Be("scripted");
        actual.Finding.Should().Be("The service of the provider refused the key. OpenAI request failed with status 401: Incorrect API key provided: [secret removed].");
    }

    [Theory]
    [InlineData(anotherKey)]
    [InlineData("")]
    public async Task Check_Should_KeepTheKeyOfItsRequestToItself_WhenAClientReplacesOrRemovesItMeanwhile(string next)
    {
        var client = ClientOf(await StartAsync(OptionsOf("replaced") with { Key = key }));
        var before = await client.GetServiceAsync(Token);
        Func<CancellationToken, Task<LanguageModelResponse>> refuses = async _ =>
        {
            await client.ChangeKeyAsync("gapgpt", new(Key: next), Token);

            throw new LanguageModelException($"Incorrect API key provided: {key}.", 401);
        };

        Models.Enqueue(new ScriptedModel(refuses));

        var actual = await client.CheckProviderAsync(Token);

        // The service holds the key no more, and it is a secret as before.
        actual.KeySet.Should().BeTrue();
        actual.KeyRevision.Should().NotBeNull().And.Be(before.KeyRevision);
        actual.Finding.Should().Be("The service of the provider refused the key. Incorrect API key provided: [secret removed].");
        (await client.GetServiceAsync(Token)).KeyRevision.Should().NotBe(before.KeyRevision);
    }

    [Fact]
    public async Task Check_Should_NameTheSettingsOfItsRequest_WhenAClientChangesThemMeanwhile()
    {
        var client = ClientOf(await StartAsync(OptionsOf("meanwhile") with { Key = key }));
        var before = await client.GetServiceAsync(Token);
        Func<CancellationToken, Task<LanguageModelResponse>> answersLate = async _ =>
        {
            await client.ChangeProviderAsync(new("local", "http://127.0.0.1:8113/local/v1/"), Token);
            await client.UpdateSettingsAsync(new() { ["model"] = "another" }, Token);

            return new("ok", FinishReason.Stop, new TokenUsage(10, 5));
        };

        Models.Enqueue(new ScriptedModel(answersLate));

        var actual = await client.CheckProviderAsync(Token);
        var after = await client.GetServiceAsync(Token);

        before.KeyRevision.Should().NotBeNull();
        actual.Should().Be(new CheckInfo(true, before.Provider, before.Address, before.Model, KeySet: true, actual.Seconds, "The model 'scripted' answered.")
        {
            KeyRevision = before.KeyRevision,
        });
        (after.Provider, after.Address, after.Model, after.KeySet, after.KeyRevision).Should().Be(("local", "http://127.0.0.1:8113/local/v1/", "another", false, null));
    }

    [Fact]
    public async Task Check_Should_SayThatTheAddressDoesNotAnswerAsTheProviderDoes()
    {
        await using var provider = await FakeProvider.StartAsync(200, "<html>A page of another server</html>", "text/html");
        var client = ClientOf(await StartAsync(OptionsOf("page") with { Models = null }));

        await client.ChangeProviderAsync(new("local", provider.Address.ToString()), Token);

        var actual = await client.CheckProviderAsync(Token);

        actual.Succeeded.Should().BeFalse();
        actual.Finding.Should().Be("The address answered, but not as the service of the provider 'local' answers. Check the address and the provider.");
    }

    [Theory]
    [InlineData(401, true, "The service of the provider refused the key. The call failed.")]
    [InlineData(403, false, "The service of the provider asks for a key, and the agent service has none for the provider 'gapgpt'. The call failed.")]
    [InlineData(404, false, "The service of the provider knows no such address, or no model 'scripted'. The call failed.")]
    [InlineData(500, false, "The service of the provider refused the request. The call failed.")]
    public async Task Check_Should_ExplainTheStatusOfAFailedCall(int status, bool withKey, string finding)
    {
        var client = ClientOf(await StartAsync(OptionsOf("status") with { Key = withKey ? key : string.Empty }));

        Models.Enqueue(new ScriptedModel(new LanguageModelException("The call failed.", status)));

        var actual = await client.CheckProviderAsync(Token);

        actual.Succeeded.Should().BeFalse();
        actual.KeySet.Should().Be(withKey);
        actual.Finding.Should().Be(finding);
    }

    [Fact]
    public async Task Check_Should_SayThatTheServiceOfTheProviderCannotBeReached_OrThatItsAnswerCannotBeUsed()
    {
        Models.Enqueue(new ScriptedModel(new LanguageModelException("GapGPT request could not be sent.", new HttpRequestException("No connection could be made."))));
        Models.Enqueue(new ScriptedModel(new LanguageModelException("GapGPT response contains no choices.")));
        Models.Enqueue(new ScriptedModel(new JsonException("The answer is no JSON.")));

        var unreachable = await Client.CheckProviderAsync(Token);
        var unusable = await Client.CheckProviderAsync(Token);
        var unreadable = await Client.CheckProviderAsync(Token);

        unreachable.Finding.Should().Be("The service of the provider cannot be reached at http://127.0.0.1:9/gapgpt/v1/. No connection could be made.");
        unusable.Finding.Should().Be("The service of the provider gave an answer that cannot be used. GapGPT response contains no choices.");
        unreadable.Finding.Should().StartWith("The address answered, but not as the service of the provider 'gapgpt' answers.");
        new[] { unreachable, unusable, unreadable }.Should().OnlyContain(check => !check.Succeeded);
    }

    [Fact]
    public async Task Check_Should_GiveUp_WhenNoAnswerComesInItsTime()
    {
        var client = ClientOf(await StartAsync(OptionsOf("slow") with { CheckTimeout = TimeSpan.FromMilliseconds(200) }));

        Models.Enqueue(new ScriptedModel(ScriptedModel.Forever));

        var actual = await client.CheckProviderAsync(Token);

        actual.Succeeded.Should().BeFalse();
        actual.Finding.Should().Be("No answer came within 0.2 seconds.");
        actual.Seconds.Should().BeGreaterThan(0.1);
    }

    [Fact]
    public async Task Check_Should_SendNothing_WhenTheSettingsCannotBeUsed()
    {
        var invalid = Path.Combine(Root, "invalid.json");

        await File.WriteAllTextAsync(invalid, """{ "maxIterations": 0 }""", Token);

        var client = ClientOf(await StartAsync(OptionsOf("invalid") with { SettingsFiles = [SettingsFile, invalid] }));

        var actual = await client.CheckProviderAsync(Token);

        actual.Succeeded.Should().BeFalse();
        actual.Model.Should().BeNull();
        actual.Seconds.Should().Be(0);
        actual.Finding.Should().StartWith("Nothing was sent, because the settings cannot be used. The configuration of the agent is not valid.");
        Models.Should().BeEmpty();
    }
}
