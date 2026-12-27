using System.Net;
using MTPR.Agent.Client;
using MTPR.Agent.Hosting;
using MTPR.Agent.Service.Tests.TestDoubles;

namespace MTPR.Agent.Service.Tests;

public sealed class ProviderTests : ServiceTest
{
    private const string sent = "sk-a-key-that-a-client-sent";
    private const string inVariable = "sk-the-key-in-a-variable";

    private static readonly Dictionary<string, string> variables = new()
    {
        ["PROVIDER_API_KEY"] = inVariable,
        ["SHORT_KEY"] = "abc",
        ["COLOUR"] = "a-long-value-of-a-colour",
    };

    [Fact]
    public async Task Providers_Should_BeTheProvidersOfTheAgent()
    {
        var actual = await Client.GetProvidersAsync(Token);

        actual.Select(provider => provider.Name).Should().Equal(ProviderCatalog.Names);
        actual.Should().Contain(new ProviderInfo("gapgpt", "https://api.gapgpt.app/v1/", NeedsKey: true));
        actual.Should().Contain(new ProviderInfo("local", "http://localhost:11434/v1/", NeedsKey: false));
        actual.Where(provider => !provider.NeedsKey).Should().ContainSingle();
    }

    [Fact]
    public async Task ChangeProvider_Should_ChooseTheProviderThatTheRunsCallFromNowOn_AndShowAndWriteItsKeyNowhere()
    {
        await using var provider = await FakeProvider.StartAsync(Answer);
        var host = await StartAsync(OptionsOf("chosen") with { Models = null });
        var client = ClientOf(host);

        // An address is taken with or without the slash at its end, and a key without the spaces and the line break that came with it.
        var changed = await client.ChangeProviderAsync(new("openai-compatible", provider.Address.ToString().TrimEnd('/'), Key: $"  {sent}\n"), Token);

        changed.Provider.Should().Be("openai-compatible");
        changed.Address.Should().Be(provider.Address.ToString());
        changed.KeySet.Should().BeTrue();
        changed.KeyVariable.Should().BeNull();
        (await client.GetServiceAsync(Token)).Should().Be(changed);

        var session = await client.OpenSessionAsync(new(Workspace), Token);

        await client.StartRunAsync(session.Id, TaskRequest.Coding("What does the sample do?"), Token);

        var ended = (await EventsUntilEndAsync(session.Id, client: client))[^1];

        ended.Result!.Summary.Should().Be(Answer);
        provider.Paths.Should().AllBe("/v1/chat/completions");
        provider.Authorizations.Should().AllBe("Bearer " + sent);

        using (var http = RawClient(host.Handshake))
        {
            (await http.GetStringAsync("v1/service", Token)).Should().NotContain(sent);
        }

        await host.DisposeAsync();

        Directory.EnumerateFiles(Path.Combine(Root, "chosen"), "*", SearchOption.AllDirectories)
            .Select(File.ReadAllText)
            .Should().NotBeEmpty().And.NotContain(content => content.Contains(sent, StringComparison.Ordinal));
    }

    [Fact]
    public async Task ChangeProvider_Should_OutliveTheService_ButAKeyThatAClientSentShouldNot()
    {
        var options = OptionsOf("kept") with { Address = null };
        var first = await StartAsync(options);
        var client = ClientOf(first);
        var before = await client.GetServiceAsync(Token);

        // A service that was started without a provider calls the first provider of the agent, until a client chooses another one.
        before.Provider.Should().Be("gapgpt");
        before.Address.Should().Be("https://api.gapgpt.app/v1/");
        before.KeySet.Should().BeFalse();

        await client.ChangeProviderAsync(new("local", "http://127.0.0.1:8113/local/v1", Key: sent), Token);
        await first.DisposeAsync();

        var again = await ClientOf(await StartAsync(options)).GetServiceAsync(Token);

        again.Provider.Should().Be("local");
        again.Address.Should().Be("http://127.0.0.1:8113/local/v1/");
        again.KeySet.Should().BeFalse();
        again.KeyVariable.Should().BeNull();
    }

    [Fact]
    public async Task ChangeProvider_Should_KeepTheNameOfAVariable_AndReadItsKeyAgainWhenTheServiceStartsAgain()
    {
        await using var provider = await FakeProvider.StartAsync(Answer);
        var options = OptionsOf("variable") with { Address = null, Models = null, Environment = variables };
        var first = await StartAsync(options);

        var changed = await ClientOf(first).ChangeProviderAsync(new("openai-compatible", provider.Address.ToString(), KeyVariable: "PROVIDER_API_KEY"), Token);

        changed.KeySet.Should().BeTrue();
        changed.KeyVariable.Should().Be("PROVIDER_API_KEY");

        await first.DisposeAsync();

        File.ReadAllText(Path.Combine(Root, "variable", "provider.json")).Should().Contain("PROVIDER_API_KEY").And.NotContain(inVariable);

        var second = await StartAsync(options);
        var client = ClientOf(second);

        (await client.GetServiceAsync(Token)).Should().Be(changed);

        var session = await client.OpenSessionAsync(new(Workspace), Token);

        await client.StartRunAsync(session.Id, TaskRequest.Coding("What does the sample do?"), Token);
        await EventsUntilEndAsync(session.Id, client: client);

        provider.Authorizations.Should().AllBe("Bearer " + inVariable);

        await second.DisposeAsync();

        // A variable that holds no key any more leaves the provider without a key, and the service says so.
        var without = await ClientOf(await StartAsync(options with { Environment = new Dictionary<string, string>() })).GetServiceAsync(Token);

        without.Provider.Should().Be("openai-compatible");
        without.KeySet.Should().BeFalse();
        without.KeyVariable.Should().Be("PROVIDER_API_KEY");
    }

    [Fact]
    public async Task Service_Should_CallTheProviderOfItsStart_InPlaceOfTheOneThatAClientChoseBefore()
    {
        var options = OptionsOf("started") with { Address = null };
        var first = await StartAsync(options);

        await ClientOf(first).ChangeProviderAsync(new("local"), Token);
        await first.DisposeAsync();

        var withProvider = await StartAsync(options with { Provider = "anthropic" });
        var named = await ClientOf(withProvider).GetServiceAsync(Token);

        named.Provider.Should().Be("anthropic");
        named.Address.Should().Be("https://api.anthropic.com/v1/");
        named.KeySet.Should().BeFalse();

        await withProvider.DisposeAsync();

        var withKey = await StartAsync(options with { Key = "sk-the-key-of-the-service" });
        var keyed = await ClientOf(withKey).GetServiceAsync(Token);

        keyed.Provider.Should().Be("gapgpt");
        keyed.Address.Should().Be("https://api.gapgpt.app/v1/");
        keyed.KeySet.Should().BeTrue();

        await withKey.DisposeAsync();

        // The choice of the client was not lost: a service that starts without a provider calls it again.
        (await ClientOf(await StartAsync(options)).GetServiceAsync(Token)).Provider.Should().Be("local");
    }

    [Fact]
    public async Task ChangeProvider_Should_KeepTheKeyOfAProvider_UntilAClientReplacesOrRemovesIt()
    {
        var client = ClientOf(await StartAsync(OptionsOf("keys") with { Address = null, Environment = variables }));

        (await client.ChangeProviderAsync(new("gapgpt", KeyVariable: "PROVIDER_API_KEY"), Token)).KeyVariable.Should().Be("PROVIDER_API_KEY");

        // A request that names neither a key nor a variable changes the address and leaves the key as it is.
        var moved = await client.ChangeProviderAsync(new("gapgpt", "http://127.0.0.1:8113/gapgpt/v1/"), Token);

        moved.Address.Should().Be("http://127.0.0.1:8113/gapgpt/v1/");
        moved.KeySet.Should().BeTrue();
        moved.KeyVariable.Should().Be("PROVIDER_API_KEY");

        // The key of one provider is not the key of another one.
        var other = await client.ChangeProviderAsync(new("openai"), Token);

        other.Address.Should().Be("https://api.openai.com/v1/");
        other.KeySet.Should().BeFalse();
        other.KeyVariable.Should().BeNull();

        (await client.ChangeProviderAsync(new("openai", Key: sent), Token)).KeySet.Should().BeTrue();

        // The service still holds the key of the first provider, and no longer the name of the variable that it came from.
        var back = await client.ChangeProviderAsync(new("gapgpt", "  "), Token);

        back.Address.Should().Be("https://api.gapgpt.app/v1/");
        back.KeySet.Should().BeTrue();
        back.KeyVariable.Should().BeNull();

        var replaced = await client.ChangeProviderAsync(new("gapgpt", Key: sent), Token);

        replaced.KeySet.Should().BeTrue();
        replaced.KeyVariable.Should().BeNull();

        (await client.ChangeProviderAsync(new("gapgpt", Key: " "), Token)).KeySet.Should().BeFalse();
        (await client.ChangeProviderAsync(new("openai"), Token)).KeySet.Should().BeTrue();
    }

    [Theory]
    [InlineData("https://models.example/v1", "https://models.example/v1/")]
    [InlineData(" HTTP://127.0.0.1:8113/v1/ ", "http://127.0.0.1:8113/v1/")]
    public async Task ChangeProvider_Should_TakeAnAddressOnHttpAndOnHttps(string address, string expected)
    {
        var client = ClientOf(await StartAsync(OptionsOf("address") with { Address = null }));

        var actual = await client.ChangeProviderAsync(new("openai-compatible", address), Token);

        actual.Address.Should().Be(expected);
    }

    [Theory]
    [InlineData("mistral", null, null, null, "The provider 'mistral' is not known. The providers are gapgpt, openai, openai-compatible, local, anthropic, google.")]
    [InlineData("local", "ftp://example.com", null, null, "The address 'ftp://example.com' is no address of a service on HTTP or HTTPS.")]
    [InlineData("local", "no address", null, null, "The address 'no address' is no address of a service on HTTP or HTTPS.")]
    [InlineData("openai", null, sent, "PROVIDER_API_KEY", "A request names the key of a provider or the environment variable that holds it, not both.")]
    [InlineData("openai", null, null, "MISSING_KEY", "The environment variable 'MISSING_KEY' does not hold a key that the agent would keep to itself: *")]
    [InlineData("openai", null, null, "SHORT_KEY", "The environment variable 'SHORT_KEY' does not hold a key *")]
    [InlineData("openai", null, null, "COLOUR", "The environment variable 'COLOUR' does not hold a key *")]
    [InlineData("openai", null, "short", null, "A key has at least 8 characters. The agent could not keep a shorter one out of what it sends and records.")]
    [InlineData("openai", null, "sk-a key with spaces", null, "A key consists of letters, digits and signs of ASCII, without spaces and line breaks.")]
    [InlineData("openai", null, "sk-a-key-with-an-\u00e9", null, "A key consists of letters, digits and signs of ASCII, without spaces and line breaks.")]
    public async Task ChangeProvider_Should_RefuseWhatTheServiceCannotUse_AndKeepTheChoiceBefore(string provider, string? address, string? key, string? variable, string message)
    {
        var client = ClientOf(await StartAsync(OptionsOf("refused") with { Address = null, Environment = variables }));
        var before = await client.ChangeProviderAsync(new("local", Key: sent), Token);

        var act = () => client.ChangeProviderAsync(new(provider, address, key, variable), Token);

        var refused = (await act.Should().ThrowAsync<AgentServiceException>()).Which;

        refused.Status.Should().Be(HttpStatusCode.BadRequest);
        refused.Message.Should().Match(message);
        (await client.GetServiceAsync(Token)).Should().Be(before);
    }

    [Fact]
    public async Task ChangeProvider_Should_NeedARequest()
    {
        var act = () => Client.ChangeProviderAsync(null!, Token);

        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("""{"provider":"mistral","address":"http://127.0.0.1:8113/v1/"}""")]
    [InlineData("""{"provider":"local","address":"no address"}""")]
    public async Task Service_Should_Start_WithAChoiceThatItCannotRead_AsIfNoClientHadChosen(string stored)
    {
        Directory.CreateDirectory(Path.Combine(Root, "damaged"));
        await File.WriteAllTextAsync(Path.Combine(Root, "damaged", "provider.json"), stored, Token);

        var client = ClientOf(await StartAsync(OptionsOf("damaged") with { Address = null }));

        (await client.GetServiceAsync(Token)).Provider.Should().Be("gapgpt");

        // The next choice of a client replaces the file.
        (await client.ChangeProviderAsync(new("local"), Token)).Provider.Should().Be("local");
    }

    [Fact]
    public async Task Run_Should_KeepAKeyThatAClientSent_OutOfWhatItSendsToTheModel_AndOutOfWhatItRecords()
    {
        await File.WriteAllTextAsync(Path.Combine(Workspace, "notes.txt"), $"The key of the provider is {sent}.", Token);
        await Client.ChangeProviderAsync(new("gapgpt", Key: sent), Token);

        ScriptedModel model = new(ScriptedModel.ToolCall("read_file", """{"path":"notes.txt"}"""), Answer);

        Models.Enqueue(model);

        var session = await OpenAsync();

        await Client.StartRunAsync(session.Id, TaskRequest.Coding("What do the notes say?"), Token);

        var events = await EventsUntilEndAsync(session.Id);
        var read = model.Requests[^1].Messages[^1].Content;

        events[^1].Result!.Status.Should().Be("succeeded");
        read.Should().Contain("The key of the provider is [secret removed].").And.NotContain(sent);

        await Host.DisposeAsync();

        Directory.EnumerateFiles(DataDirectory, "*", SearchOption.AllDirectories)
            .Select(File.ReadAllText)
            .Should().NotBeEmpty().And.NotContain(content => content.Contains(sent, StringComparison.Ordinal));
    }
}
