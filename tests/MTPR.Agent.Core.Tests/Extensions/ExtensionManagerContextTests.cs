using MTPR.Agent.Core.Abstractions.Extensions;
using MTPR.Agent.Core.Extensions;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Models.Extensions;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Tests.TestDoubles;

namespace MTPR.Agent.Core.Tests.Extensions;

public sealed class ExtensionManagerContextTests : ExtensionManagerTestBase
{
    private const string shortened = "[Shortened by the host because the context limit was reached.]";

    private static readonly ContextRequest request = new("Add an entity.");

    [Fact]
    public async Task GetContextAsync_Should_CollectSectionsOfEveryExtension_InOrder()
    {
        var metadata = new StubContextProvider(new ContextSection("Project metadata", "12 entities."));
        var conventions = new StubContextProvider(new ContextSection("Conventions", "Use records."), new ContextSection("Layers", "Three layers."));
        var greetings = new StubContextProvider(new ContextSection("Greetings", "Call sample__greet."));
        AddExtension("mtpr", contextProviders: [metadata, conventions]);
        AddExtension("sample", contextProviders: [greetings]);
        await using var manager = await activateAsync("mtpr", "sample");

        var actual = await manager.GetContextAsync(request, TestContext.Current.CancellationToken);

        actual.Should().Equal(
            new ExtensionContextSection("mtpr", "Project metadata", "12 entities."),
            new ExtensionContextSection("mtpr", "Conventions", "Use records."),
            new ExtensionContextSection("mtpr", "Layers", "Three layers."),
            new ExtensionContextSection("sample", "Greetings", "Call sample__greet."));
        metadata.Requests.Should().Equal(request);
        greetings.Requests.Should().Equal(request);
        EventsOf(AgentEventKind.ExtensionContextProvided).Should().Equal(
            "mtpr: Project metadata (12 characters); mtpr: Conventions (12 characters); mtpr: Layers (13 characters); sample: Greetings (19 characters)");
    }

    [Fact]
    public async Task GetContextAsync_Should_ReturnNothing_When_NoExtensionProvidesContext()
    {
        AddExtension("sample", contextProviders: [new StubContextProvider()]);
        AddExtension("silent");
        await using var manager = await activateAsync("sample", "silent");

        var actual = await manager.GetContextAsync(request, TestContext.Current.CancellationToken);

        actual.Should().BeEmpty();
        EventsOf(AgentEventKind.ExtensionContextProvided).Should().BeEmpty();
    }

    [Fact]
    public async Task GetContextAsync_Should_ReturnNothing_When_ExtensionsWereNotActivated()
    {
        await using var manager = CreateManager(new StubExtensionScanner());

        var actual = await manager.GetContextAsync(request, TestContext.Current.CancellationToken);

        actual.Should().BeEmpty();
    }

    [Fact]
    public async Task GetContextAsync_Should_TidySections()
    {
        var longTitle = new string('t', 99) + "\U0001F600" + "tail";
        AddExtension("sample", contextProviders:
        [
            new StubContextProvider(
                new ContextSection("  Project \r\n metadata\t", "  12 entities.\n  "),
                new ContextSection("Empty", " \n "),
                new ContextSection("Missing", null!),
                new ContextSection(null!, "Untitled content."),
                new ContextSection("   ", "Blank title."),
                new ContextSection(new string('t', 100) + "tail", "Long title."),
                new ContextSection(longTitle, "Title cut at a character pair."))
        ]);
        await using var manager = await activateAsync("sample");

        var actual = await manager.GetContextAsync(request, TestContext.Current.CancellationToken);

        actual.Should().Equal(
            new ExtensionContextSection("sample", "Project metadata", "12 entities."),
            new ExtensionContextSection("sample", "Context", "Untitled content."),
            new ExtensionContextSection("sample", "Context", "Blank title."),
            new ExtensionContextSection("sample", new string('t', 100), "Long title."),
            new ExtensionContextSection("sample", new string('t', 99), "Title cut at a character pair."));
    }

    [Fact]
    public async Task GetContextAsync_Should_ShortenContext_When_ExtensionExceedsItsLimit()
    {
        AddExtension("sample", contextProviders:
        [
            new StubContextProvider(new ContextSection("First", "12345"), new ContextSection("Second", "abcdefghij")),
            new StubContextProvider(new ContextSection("Third", "omitted"))
        ]);
        AddExtension("other", contextProviders: [new StubContextProvider(new ContextSection("Other", "kept"))]);
        await using var manager = await activateAsync(CreateOptions(maxContextCharactersPerExtension: 8), "sample", "other");

        var actual = await manager.GetContextAsync(request, TestContext.Current.CancellationToken);

        actual.Should().Equal(
            new ExtensionContextSection("sample", "First", "12345"),
            new ExtensionContextSection("sample", "Second", $"abc{Environment.NewLine}{shortened}"),
            new ExtensionContextSection("other", "Other", "kept"));
        EventsOf(AgentEventKind.ExtensionWarning).Should().Equal(
            "Extension 'sample': The context was shortened because it exceeds the limit.");
    }

    [Fact]
    public async Task GetContextAsync_Should_ShortenContext_When_ExtensionsTogetherExceedTheLimit()
    {
        AddExtension("first", contextProviders: [new StubContextProvider(new ContextSection("First", "123456"))]);
        AddExtension("second", contextProviders: [new StubContextProvider(new ContextSection("Second", "abcdefghij"))]);
        AddExtension("third", contextProviders: [new StubContextProvider(new ContextSection("Third", "omitted"))]);
        await using var manager = await activateAsync(CreateOptions(maxContextCharacters: 10), "first", "second", "third");

        var actual = await manager.GetContextAsync(request, TestContext.Current.CancellationToken);

        actual.Should().Equal(
            new ExtensionContextSection("first", "First", "123456"),
            new ExtensionContextSection("second", "Second", $"abcd{Environment.NewLine}{shortened}"));
        EventsOf(AgentEventKind.ExtensionWarning).Should().Equal(
            "Extension 'second': The context was shortened because it exceeds the limit.",
            "Extension 'third': The context was shortened because it exceeds the limit.");
    }

    [Fact]
    public async Task GetContextAsync_Should_NotSplitCharacterPair_When_ContextIsShortened()
    {
        AddExtension("sample", contextProviders: [new StubContextProvider(new ContextSection("Faces", "ab\U0001F600cd"))]);
        await using var manager = await activateAsync(CreateOptions(maxContextCharactersPerExtension: 3), "sample");

        var actual = await manager.GetContextAsync(request, TestContext.Current.CancellationToken);

        actual.Should().Equal(new ExtensionContextSection("sample", "Faces", $"ab{Environment.NewLine}{shortened}"));
    }

    [Fact]
    public async Task GetContextAsync_Should_KeepContextOfOtherProviders_When_OneProviderFails()
    {
        var waiting = new TaskCompletionSource();
        var never = new TaskCompletionSource<IReadOnlyList<ContextSection>>();
        IContextProvider[] failing =
        [
            new StubContextProvider((_, _) => throw new InvalidOperationException("The metadata cannot be read.")),
            new StubContextProvider((_, _) =>
            {
                waiting.SetResult();

                return never.Task;
            }),
            new StubContextProvider((_, _) => Task.FromResult<IReadOnlyList<ContextSection>>(null!)),
            new StubContextProvider(new ContextSection("Kept", "Before the missing section."), null!)
        ];
        AddExtension("broken", contextProviders: failing);
        AddExtension("sample", contextProviders: [new StubContextProvider(new ContextSection("Greetings", "Call sample__greet."))]);
        await using var manager = await activateAsync("broken", "sample");
        var collection = manager.GetContextAsync(request, TestContext.Current.CancellationToken);
        await waiting.Task;

        Time.Advance(ExtensionOptions.DefaultHookTimeout);

        var actual = await collection;

        actual.Should().Equal(
            new ExtensionContextSection("broken", "Kept", "Before the missing section."),
            new ExtensionContextSection("sample", "Greetings", "Call sample__greet."));

        var failures = EventsOf(AgentEventKind.ExtensionFailed);

        failures.Should().HaveCount(4).And.OnlyContain(message => message.StartsWith("Extension 'broken': A context provider failed: "));
        failures[0].Should().EndWith("The metadata cannot be read.");
        failures[1].Should().EndWith("The extension did not respond within 30 seconds.");
    }

    [Fact]
    public async Task GetContextAsync_Should_Cancel_When_CallerCancels()
    {
        using var source = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var second = new StubContextProvider(new ContextSection("Second", "Never requested."));
        AddExtension("sample", contextProviders:
        [
            new StubContextProvider(async (_, token) =>
            {
                await source.CancelAsync();
                await Task.Delay(Timeout.Infinite, token);

                return [];
            }),
            second
        ]);
        await using var manager = await activateAsync("sample");

        var act = () => manager.GetContextAsync(request, source.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
        second.Requests.Should().BeEmpty();
        EventsOf(AgentEventKind.ExtensionFailed).Should().BeEmpty();
    }

    [Fact]
    public async Task GetContextAsync_Should_Throw_When_RequestIsNull()
    {
        await using var manager = CreateManager(new StubExtensionScanner());

        var act = () => manager.GetContextAsync(null!, TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    private Task<ExtensionManager> activateAsync(params string[] ids) => activateAsync(null, ids);

    private async Task<ExtensionManager> activateAsync(ExtensionOptions? options, params string[] ids)
    {
        var manager = CreateManager(options, [.. ids.Select(id => Discover(id))]);

        await manager.ActivateAsync(Services, TestContext.Current.CancellationToken);

        return manager;
    }
}
