using System.Net;
using MTPR.Agent.Client;
using MTPR.Agent.Hosting;
using MTPR.Agent.Service.Tests.TestDoubles;

namespace MTPR.Agent.Service.Tests;

public sealed class ProviderTests : ServiceTest
{
    private const string sent = "sk-a-key-that-a-client-sent";
    private const string sentLater = "sk-a-key-that-a-client-sent-later";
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

        withoutRevision(await client.GetServiceAsync(Token)).Should().Be(withoutRevision(changed));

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
    public async Task ChangeProvider_Should_SayWhyTheChoiceCannotBeWritten_AndKeepTheChoiceBefore()
    {
        var client = ClientOf(await StartAsync(OptionsOf("unwritten") with { Address = null, Environment = variables }));
        var before = await client.ChangeProviderAsync(new("local", "http://127.0.0.1:8113/local/v1/", Key: sent), Token);
        var file = Path.Combine(Root, "unwritten", "provider.json");
        var written = await File.ReadAllTextAsync(file, Token);
        Func<Task>[] changes =
        [
            () => client.ChangeProviderAsync(new("openai", Key: sentLater), Token),
            () => client.ChangeKeyAsync("local", new(KeyVariable: "PROVIDER_API_KEY"), Token),
        ];

        // Something that is no file has the name of the file that the service writes first, so the service cannot write it, as on a disk that is full.
        var occupied = Directory.CreateDirectory(file + ".proposed");

        foreach (var change in changes)
        {
            var refused = (await change.Should().ThrowAsync<AgentServiceException>()).Which;

            // The status tells a client that nothing is changed.
            refused.Status.Should().Be(HttpStatusCode.BadRequest);
            refused.Message.Should().Match($"The agent service cannot write '{file}'. ?*").And.NotContain(sentLater);
            (await client.GetServiceAsync(Token)).Should().Be(before);
            (await File.ReadAllTextAsync(file, Token)).Should().Be(written);
        }

        occupied.Delete();

        // The key went with the choice that was not kept.
        (await client.ChangeProviderAsync(new("openai"), Token)).KeySet.Should().BeFalse();
    }

    [Fact]
    public async Task ChangeProvider_Should_NeedARequest()
    {
        var act = () => Client.ChangeProviderAsync(null!, Token);

        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact]
    public async Task ChangeKey_Should_LeaveTheProviderAndItsAddress_AndShowAndWriteTheKeyNowhere()
    {
        await using var provider = await FakeProvider.StartAsync(Answer);
        var host = await StartAsync(OptionsOf("key") with { Address = null, Models = null });
        var client = ClientOf(host);
        var before = await client.ChangeProviderAsync(new("openai-compatible", provider.Address.ToString()), Token);

        before.KeySet.Should().BeFalse();

        var changed = await client.ChangeKeyAsync("openai-compatible", new(Key: $"  {sent}\n"), Token);

        withoutRevision(changed).Should().Be(before with { KeySet = true });
        (await client.GetServiceAsync(Token)).Should().Be(changed);

        var session = await client.OpenSessionAsync(new(Workspace), Token);

        await client.StartRunAsync(session.Id, TaskRequest.Coding("What does the sample do?"), Token);
        await EventsUntilEndAsync(session.Id, client: client);

        provider.Authorizations.Should().NotBeEmpty().And.AllBe("Bearer " + sent);

        using (var http = RawClient(host.Handshake))
        {
            (await http.GetStringAsync("v1/service", Token)).Should().NotContain(sent);
        }

        await host.DisposeAsync();

        Directory.EnumerateFiles(Path.Combine(Root, "key"), "*", SearchOption.AllDirectories)
            .Select(File.ReadAllText)
            .Should().NotBeEmpty().And.NotContain(content => content.Contains(sent, StringComparison.Ordinal));
    }

    [Fact]
    public async Task ChangeKey_Should_BeAboutTheProviderThatItNames_WhicheverTheRunsCall()
    {
        var client = ClientOf(await StartAsync(OptionsOf("other-key") with { Address = null, Environment = variables }));
        var before = await client.ChangeProviderAsync(new("local", "http://127.0.0.1:8113/local/v1/"), Token);

        // The runs go on with their provider, which has no key, and the service speaks about that one only.
        (await client.ChangeKeyAsync("gapgpt", new(Key: sent), Token)).Should().Be(before);
        (await client.ChangeKeyAsync("openai", new(KeyVariable: "PROVIDER_API_KEY"), Token)).Should().Be(before);

        (await client.ChangeProviderAsync(new("gapgpt"), Token)).KeySet.Should().BeTrue();

        // The name of a variable is kept with the provider that the runs call. For another one the service holds what the variable held.
        var chosen = await client.ChangeProviderAsync(new("openai"), Token);

        chosen.KeySet.Should().BeTrue();
        chosen.KeyVariable.Should().BeNull();

        (await client.ChangeKeyAsync("gapgpt", new(Key: string.Empty), Token)).Should().Be(chosen);
        (await client.ChangeProviderAsync(new("gapgpt"), Token)).KeySet.Should().BeFalse();
        (await client.ChangeProviderAsync(new("openai"), Token)).KeySet.Should().BeTrue();
    }

    [Fact]
    public async Task ChangeKey_Should_KeepTheNameOfAVariable_UntilAClientReplacesOrRemovesTheKey()
    {
        var options = OptionsOf("key-variable") with { Address = null, Environment = variables };
        var first = await StartAsync(options);
        var without = await ClientOf(first).ChangeProviderAsync(new("local", "http://127.0.0.1:8113/local/v1/"), Token);
        var named = await ClientOf(first).ChangeKeyAsync("local", new(KeyVariable: "PROVIDER_API_KEY"), Token);

        withoutRevision(named).Should().Be(without with { KeySet = true, KeyVariable = "PROVIDER_API_KEY" });

        await first.DisposeAsync();

        File.ReadAllText(Path.Combine(Root, "key-variable", "provider.json")).Should().Contain("PROVIDER_API_KEY").And.NotContain(inVariable);

        var second = await StartAsync(options);

        withoutRevision(await ClientOf(second).GetServiceAsync(Token)).Should().Be(withoutRevision(named));

        // A key takes the place of the variable, so the service does not read it from there when it starts the next time.
        withoutRevision(await ClientOf(second).ChangeKeyAsync("local", new(Key: sent), Token)).Should().Be(without with { KeySet = true });

        await second.DisposeAsync();

        var client = ClientOf(await StartAsync(options));

        (await client.GetServiceAsync(Token)).Should().Be(without);

        // Removing the key removes the name of the variable as well.
        withoutRevision(await client.ChangeKeyAsync("local", new(KeyVariable: "PROVIDER_API_KEY"), Token)).Should().Be(withoutRevision(named));
        (await client.ChangeKeyAsync("local", new(Key: " "), Token)).Should().Be(without);
    }

    [Fact]
    public async Task ChangeKey_Should_KeepTheChoiceOfAClient_WhenTheServiceWasStartedWithAProvider()
    {
        var options = OptionsOf("key-at-start") with { Address = null };
        var first = await StartAsync(options);

        await ClientOf(first).ChangeProviderAsync(new("local"), Token);
        await first.DisposeAsync();

        var second = await StartAsync(options with { Provider = "anthropic" });

        (await ClientOf(second).ChangeKeyAsync("anthropic", new(Key: sent), Token)).KeySet.Should().BeTrue();

        await second.DisposeAsync();

        // A key is no choice of a provider, so a service that starts without one calls the one that the client chose.
        (await ClientOf(await StartAsync(options)).GetServiceAsync(Token)).Provider.Should().Be("local");
    }

    [Fact]
    public async Task ChangeKey_Should_KeepWhatAnotherClientChanges_WhenTheyChangeAtOnce()
    {
        var host = await StartAsync(OptionsOf("at-once") with { Address = null });
        var client = ClientOf(host);
        var other = ClientOf(host, "console");

        for (var port = 8101; port <= 8120; port++)
        {
            var address = $"http://127.0.0.1:{port}/gapgpt/v1/";

            await client.ChangeKeyAsync("gapgpt", new(Key: string.Empty), Token);
            await Task.WhenAll(client.ChangeKeyAsync("gapgpt", new(Key: sent), Token), other.ChangeProviderAsync(new("gapgpt", address), Token));

            var service = await client.GetServiceAsync(Token);

            service.Address.Should().Be(address);
            service.KeySet.Should().BeTrue();
        }
    }

    [Theory]
    [InlineData(sent, "PROVIDER_API_KEY", "A request names the key of a provider or the environment variable that holds it, not both.")]
    [InlineData(null, null, "A request names the key of a provider or the environment variable that holds it.")]
    [InlineData(null, "MISSING_KEY", "The environment variable 'MISSING_KEY' does not hold a key that the agent would keep to itself: *")]
    [InlineData(null, "SHORT_KEY", "The environment variable 'SHORT_KEY' does not hold a key *")]
    [InlineData("short", null, "A key has at least 8 characters. The agent could not keep a shorter one out of what it sends and records.")]
    [InlineData("sk-a key with spaces", null, "A key consists of letters, digits and signs of ASCII, without spaces and line breaks.")]
    public async Task ChangeKey_Should_RefuseWhatTheServiceCannotUse_AndKeepTheKeyBefore(string? key, string? variable, string message)
    {
        var client = ClientOf(await StartAsync(OptionsOf("refused-key") with { Address = null, Environment = variables }));
        var before = await client.ChangeProviderAsync(new("openai", KeyVariable: "PROVIDER_API_KEY"), Token);

        var act = () => client.ChangeKeyAsync("openai", new(key, variable), Token);

        var refused = (await act.Should().ThrowAsync<AgentServiceException>()).Which;

        refused.Status.Should().Be(HttpStatusCode.BadRequest);
        refused.Message.Should().Match(message);
        (await client.GetServiceAsync(Token)).Should().Be(before);
    }

    [Theory]
    [InlineData("mistral")]
    [InlineData("GapGPT")]
    [InlineData("a/b")]
    public async Task ChangeKey_Should_NeedAProviderThatTheServiceKnows(string provider)
    {
        var act = () => Client.ChangeKeyAsync(provider, new(Key: sent), Token);

        var refused = (await act.Should().ThrowAsync<AgentServiceException>()).Which;

        refused.Status.Should().Be(HttpStatusCode.NotFound);
        refused.Message.Should().Be($"The provider '{provider}' is not known. The providers are gapgpt, openai, openai-compatible, local, anthropic, google.");
    }

    [Fact]
    public async Task ChangeKey_Should_NeedAProviderAndARequest()
    {
        var withoutProvider = () => Client.ChangeKeyAsync(" ", new(Key: sent), Token);
        var withoutRequest = () => Client.ChangeKeyAsync("gapgpt", null!, Token);

        await withoutProvider.Should().ThrowAsync<ArgumentException>();
        await withoutRequest.Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact]
    public async Task KeyRevision_Should_BeAnotherOne_WithEveryOtherKeyOfTheProvider()
    {
        var client = ClientOf(await StartAsync(OptionsOf("other-keys") with { Address = null, Environment = variables }));

        (await client.GetServiceAsync(Token)).KeyRevision.Should().BeNull();

        var first = await client.ChangeKeyAsync("gapgpt", new(Key: sent), Token);
        var replaced = await client.ChangeKeyAsync("gapgpt", new(Key: sentLater), Token);
        var named = await client.ChangeProviderAsync(new("gapgpt", KeyVariable: "PROVIDER_API_KEY"), Token);
        var removed = await client.ChangeKeyAsync("gapgpt", new(Key: string.Empty), Token);

        // The service forgot the first key, so it does not know that this one is the same.
        var again = await client.ChangeProviderAsync(new("gapgpt", Key: sent), Token);

        removed.KeyRevision.Should().BeNull();
        new[] { first, replaced, named, again }.Should().OnlyContain(service => service.KeySet);
        new[] { first.KeyRevision, replaced.KeyRevision, named.KeyRevision, again.KeyRevision }.Should().NotContainNulls().And.OnlyHaveUniqueItems();
    }

    [Fact]
    public async Task KeyRevision_Should_Stay_AsLongAsTheProviderHasTheSameKey()
    {
        var client = ClientOf(await StartAsync(OptionsOf("same-key") with { Address = null, Environment = variables }));
        var before = await client.ChangeKeyAsync("gapgpt", new(Key: inVariable), Token);

        before.KeyRevision.Should().NotBeNull();
        (await client.GetServiceAsync(Token)).Should().Be(before);

        // The same key can come again, from a client or from a variable.
        (await client.ChangeKeyAsync("gapgpt", new(Key: $"  {inVariable}\n"), Token)).Should().Be(before);
        (await client.ChangeProviderAsync(new("gapgpt", Key: inVariable), Token)).Should().Be(before);
        (await client.ChangeKeyAsync("gapgpt", new(KeyVariable: "PROVIDER_API_KEY"), Token)).Should().Be(before with { KeyVariable = "PROVIDER_API_KEY" });
        (await client.ChangeKeyAsync("gapgpt", new(Key: inVariable), Token)).Should().Be(before);

        // What else changes is not the key.
        await client.UpdateSettingsAsync(new() { ["model"] = "another" }, Token);

        var moved = await client.ChangeProviderAsync(new("gapgpt", "http://127.0.0.1:8113/gapgpt/v1/"), Token);

        moved.Should().Be(before with { Address = "http://127.0.0.1:8113/gapgpt/v1/", Model = "another" });
        (await client.ChangeKeyAsync("openai", new(Key: sent), Token)).Should().Be(moved);

        // The runs can call another provider for a while. Its key is another one, and the service holds the first one all the time.
        var other = await client.ChangeProviderAsync(new("openai"), Token);

        other.KeyRevision.Should().NotBeNull().And.NotBe(before.KeyRevision);
        (await client.ChangeProviderAsync(new("gapgpt"), Token)).KeyRevision.Should().Be(before.KeyRevision);
    }

    [Fact]
    public async Task KeyRevision_Should_SayNothingAboutTheKey_AndBeWrittenNowhere()
    {
        var host = await StartAsync(OptionsOf("revision") with { Address = null, Key = sent });
        var other = await StartAsync(OptionsOf("other-revision") with { Address = null, Key = sent });
        var revision = (await ClientOf(host).GetServiceAsync(Token)).KeyRevision;

        // The same key has another revision for another provider and in another service, which nothing would have that comes from the key.
        string?[] revisions =
        [
            revision,
            (await ClientOf(host).ChangeProviderAsync(new("openai", Key: sent), Token)).KeyRevision,
            (await ClientOf(other).GetServiceAsync(Token)).KeyRevision,
        ];

        revisions.Should().NotContainNulls().And.OnlyHaveUniqueItems();

        await host.DisposeAsync();

        Directory.EnumerateFiles(Path.Combine(Root, "revision"), "*", SearchOption.AllDirectories)
            .Select(File.ReadAllText)
            .Should().NotBeEmpty().And.NotContain(content => content.Contains(revision!, StringComparison.Ordinal));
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

    [Fact]
    public async Task Run_Should_KeepAKeyThatItsProviderRepeats_OutOfItsOutcome_AndOutOfWhatTheNextProviderGets()
    {
        await using var refusing = await FakeProvider.StartRefusingAsync(sent);
        await using var next = await FakeProvider.StartAsync(Answer);
        var client = ClientOf(await StartAsync(OptionsOf("repeated") with { Address = null, Models = null }));

        await client.ChangeProviderAsync(new("openai-compatible", refusing.Address.ToString(), Key: sent), Token);

        var session = await client.OpenSessionAsync(new(Workspace), Token);
        var run = await client.StartRunAsync(session.Id, TaskRequest.Message("What does the sample do?"), Token);
        var ended = (await EventsUntilEndAsync(session.Id, client: client))[^1];

        refusing.Authorizations.Should().Equal("Bearer " + sent);
        ended.Result!.Status.Should().Be("failed");
        ended.Result.Summary.Should().Contain("Incorrect API key provided: [secret removed].").And.NotContain(sent);
        (await client.GetRunAsync(session.Id, run.Id, Token)).Result!.Summary.Should().Be(ended.Result.Summary);

        // The conversation goes on with another provider, which is told how the message before ended.
        await client.ChangeProviderAsync(new("openai", next.Address.ToString(), Key: sentLater), Token);
        await client.StartRunAsync(session.Id, TaskRequest.Message("And now?"), Token);
        await EventsUntilEndAsync(session.Id, ended.Sequence, client);

        next.Bodies.Should().ContainSingle().Which.Should().Contain("Incorrect API key provided: [secret removed].").And.NotContain(sent);
    }

    [Fact]
    public async Task Run_Should_WriteAKeyThatItsProviderRepeatsNowhere_AlsoWhenAClientReplacesItMeanwhile()
    {
        var written = Path.Combine(Root, "written");
        var knowledge = Path.Combine(written, "knowledge");
        var memory = Path.Combine(written, "memory.json");
        var checkpoints = Path.Combine(written, "checkpoints");

        Directory.CreateDirectory(knowledge);

        await using var refusing = await FakeProvider.StartRefusingAsync(sent);
        var host = await StartAsync(OptionsOf(Path.Combine("written", "data")) with { Address = null, Models = null });
        var client = ClientOf(host);

        await client.ChangeProviderAsync(new("openai-compatible", refusing.Address.ToString(), Key: sent), Token);

        refusing.Meanwhile = () => client.ChangeKeyAsync("openai-compatible", new(Key: sentLater), Token);

        var session = await client.OpenSessionAsync(new(Workspace, new([knowledge], memory), checkpoints), Token);

        await client.StartRunAsync(session.Id, TaskRequest.Engineering("Greet Ada."), Token);
        await EventsUntilEndAsync(session.Id, client: client);
        await host.DisposeAsync();

        // The memory and the checkpoint keep how the task ended.
        File.ReadAllText(memory).Should().Contain("Incorrect API key provided: [secret removed].");
        File.ReadAllText(Directory.EnumerateFiles(checkpoints).Single()).Should().Contain("Incorrect API key provided: [secret removed].");
        Directory.EnumerateFiles(written, "*", SearchOption.AllDirectories)
            .Select(File.ReadAllText)
            .Should().NotContain(content => content.Contains(sent, StringComparison.Ordinal));
    }

    // A key has another revision after every start of a service, and with every other key, so it is left out where all the rest is compared.
    private static ServiceInfo withoutRevision(ServiceInfo service) => service with { KeyRevision = null };
}
