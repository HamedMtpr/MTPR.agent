using MTPR.Agent.Core.Abstractions.Extensions;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Models.Extensions;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Tests.TestDoubles;

namespace MTPR.Agent.Core.Tests.Extensions;

public sealed class ExtensionManagerActivationTests : ExtensionManagerTestBase
{
    private const string greetingSchema = """
        {
          "type": "object",
          "properties": { "greeting": { "type": "string" } },
          "required": ["greeting"],
          "additionalProperties": false
        }
        """;

    private static readonly string sampleDirectory = Path.Combine(ExtensionsRoot, "sample");

    [Fact]
    public async Task ActivateAsync_Should_StartExtension_AndExposeItsTools()
    {
        AddExtension(
            "sample",
            tools: [new StubTool("sample__read"), new WorkspaceChangingStubTool("sample__write")],
            contextProviders: [new StubContextProvider()]);
        await using var manager = CreateManager(null, Discover("sample"));

        await manager.ActivateAsync(Services, TestContext.Current.CancellationToken);

        manager.Extensions.Should().BeEquivalentTo(
        [
            new ExtensionStatus(
                "sample",
                "1.0.0",
                sampleDirectory,
                ExtensionState.Active,
                "Activated with 2 tool(s) and 1 context provider(s).",
                ["sample__read", "sample__write"])
        ]);
        manager.Tools.Select(tool => tool.Definition.Name).Should().Equal("sample__read", "sample__write");
        manager.WorkspaceChangingTools.Should().BeEquivalentTo("sample__write");
        Loader.LoadedIds.Should().Equal("sample");
        EventsOf(AgentEventKind.ExtensionActivated).Should().Equal(
            "Extension 'sample': Activated with 2 tool(s) and 1 context provider(s).");
        Logger.Events.Should().OnlyContain(agentEvent => agentEvent.Iteration == 0);
    }

    [Fact]
    public async Task ActivateAsync_Should_DiscoverExtensionsInConfiguredDirectories()
    {
        var scanner = new StubExtensionScanner();
        await using var manager = CreateManager(scanner);

        await manager.ActivateAsync(Services, TestContext.Current.CancellationToken);

        scanner.Directories.Should().Equal(ExtensionsRoot);
        manager.Extensions.Should().BeEmpty();
        manager.Tools.Should().BeEmpty();
        manager.WorkspaceChangingTools.Should().BeEmpty();
        Logger.Events.Should().BeEmpty();
    }

    [Fact]
    public async Task ActivateAsync_Should_GiveExtensionItsManifestSettingsAndHostServices()
    {
        var (extension, _) = AddExtension("sample");
        var options = CreateOptions("""{ "extensions": { "sample": { "settings": { "greeting": "Hi" } } } }""");
        var services = Services;
        await using var manager = CreateManager(options, Discover("sample"));

        await manager.ActivateAsync(services, TestContext.Current.CancellationToken);

        var context = extension.Context!;
        var escape = () => context.PathPolicy.Resolve("../outside.txt");

        context.Manifest.Should().Be(ExtensionTestData.CreateManifest("sample"));
        context.Directory.Should().Be(sampleDirectory);
        context.WorkspaceRoot.Should().Be(WorkspaceRoot);
        context.Configuration.GetProperty("greeting").GetString().Should().Be("Hi");
        context.PathPolicy.Resolve("src/A.cs").Should().Be(Path.Combine(WorkspaceRoot, "src", "A.cs"));
        escape.Should().Throw<PolicyViolationException>();
        context.CommandRunner.Should().BeSameAs(services.CommandRunner);
        context.CommandPolicy.Should().BeSameAs(services.CommandPolicy);
    }

    [Fact]
    public async Task ActivateAsync_Should_GiveExtensionEmptySettings_When_UserConfiguredNothing()
    {
        var (extension, _) = AddExtension("sample");
        await using var manager = CreateManager(null, Discover("sample"));

        await manager.ActivateAsync(Services, TestContext.Current.CancellationToken);

        extension.Context!.Configuration.GetRawText().Should().Be("{}");
    }

    [Fact]
    public async Task ActivateAsync_Should_AttributeApprovalRequestsToExtension()
    {
        var (extension, _) = AddExtension("sample");
        await using var manager = CreateManager(null, Discover("sample"));
        await manager.ActivateAsync(Services, TestContext.Current.CancellationToken);

        var approved = await extension.Context!.ApprovalService.RequestApprovalAsync(
            "sample__write",
            "Write 3 files.",
            TestContext.Current.CancellationToken);

        approved.Should().BeTrue();
        Approval.Requests.Should().Equal(("sample__write", "Extension 'sample': Write 3 files."));
    }

    [Fact]
    public async Task ActivateAsync_Should_NotLoadExtension_When_ConfigurationDisablesIt()
    {
        AddExtension("sample", tools: [new StubTool("sample__read")]);
        var options = CreateOptions("""{ "extensions": { "sample": { "enabled": false } } }""");
        await using var manager = CreateManager(options, Discover("sample"));

        await manager.ActivateAsync(Services, TestContext.Current.CancellationToken);

        manager.Extensions.Should().BeEquivalentTo(
        [
            new ExtensionStatus("sample", "1.0.0", sampleDirectory, ExtensionState.Disabled, "Disabled by the configuration.", [])
        ]);
        manager.Tools.Should().BeEmpty();
        Loader.LoadedIds.Should().BeEmpty();
        EventsOf(AgentEventKind.ExtensionDisabled).Should().Equal("Extension 'sample': Disabled by the configuration.");
    }

    [Fact]
    public async Task ActivateAsync_Should_ReportExtension_When_ItsManifestWasRejected()
    {
        var directory = Path.Combine(ExtensionsRoot, "broken");
        var scanner = new StubExtensionScanner(() => new([], [new RejectedExtension(directory, "The manifest is not valid JSON.")]));
        await using var manager = CreateManager(scanner);

        await manager.ActivateAsync(Services, TestContext.Current.CancellationToken);

        manager.Extensions.Should().BeEquivalentTo(
        [
            new ExtensionStatus("broken", string.Empty, directory, ExtensionState.Failed, "The manifest is not valid JSON.", [])
        ]);
        EventsOf(AgentEventKind.ExtensionFailed).Should().Equal("Extension 'broken': The manifest is not valid JSON.");
    }

    [Fact]
    public async Task ActivateAsync_Should_ContinueWithoutExtensions_When_DiscoveryFails()
    {
        var scanner = new StubExtensionScanner(() => throw new UnauthorizedAccessException("Access to the path is denied."));
        await using var manager = CreateManager(scanner);

        await manager.ActivateAsync(Services, TestContext.Current.CancellationToken);

        manager.Extensions.Should().BeEmpty();
        manager.Tools.Should().BeEmpty();
        EventsOf(AgentEventKind.ExtensionFailed).Should().Equal("The extensions could not be discovered: Access to the path is denied.");
    }

    [Fact]
    public async Task ActivateAsync_Should_Cancel_When_CallerCancelsDuringDiscovery()
    {
        using var source = new CancellationTokenSource();
        await source.CancelAsync();
        await using var manager = CreateManager(new StubExtensionScanner());

        var act = () => manager.ActivateAsync(Services, source.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
        Logger.Events.Should().BeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("tools/sample")]
    public async Task ActivateAsync_Should_NotLoadExtension_When_ItIsInstalledInsideWorkspace(string location)
    {
        AddExtension("sample");
        var extension = new DiscoveredExtension(ExtensionTestData.CreateManifest("sample"), Path.Combine(WorkspaceRoot, location));
        await using var manager = CreateManager(null, extension);

        await manager.ActivateAsync(Services, TestContext.Current.CancellationToken);

        var status = manager.Extensions.Should().ContainSingle().Which;

        status.State.Should().Be(ExtensionState.Failed);
        status.Detail.Should().Be(
            "The extension directory is inside the workspace. Extensions are not loaded from a location that the agent can change.");
        Loader.LoadedIds.Should().BeEmpty();
    }

    [Fact]
    public async Task ActivateAsync_Should_NotLoadExtension_When_ItsEntryAssemblyIsInsideWorkspace()
    {
        AddExtension("sample");
        var directory = Path.GetDirectoryName(WorkspaceRoot)!;
        var assembly = $"{Path.GetFileName(WorkspaceRoot)}/bin/{ExtensionTestData.AssemblyName}";
        var extension = new DiscoveredExtension(ExtensionTestData.CreateManifest("sample", assembly: assembly), directory);
        await using var manager = CreateManager(null, extension);

        await manager.ActivateAsync(Services, TestContext.Current.CancellationToken);

        var status = manager.Extensions.Should().ContainSingle().Which;

        // The extension directory is outside the workspace, but the workspace lies in it and the manifest points into the workspace.
        status.State.Should().Be(ExtensionState.Failed);
        status.Detail.Should().Be(
            "The entry assembly of the extension is inside the workspace. Extensions are not loaded from a location that the agent can change.");
        Loader.LoadedIds.Should().BeEmpty();
    }

    [Fact]
    public async Task ActivateAsync_Should_StartExtension_When_SettingsMatchSchemaOfManifest()
    {
        var (extension, _) = AddExtension("sample");
        var options = CreateOptions("""{ "extensions": { "sample": { "settings": { "greeting": "Hi" } } } }""");
        await using var manager = CreateManager(options, Discover("sample", greetingSchema));

        await manager.ActivateAsync(Services, TestContext.Current.CancellationToken);

        manager.Extensions.Should().ContainSingle().Which.State.Should().Be(ExtensionState.Active);
        extension.Context!.Configuration.GetProperty("greeting").GetString().Should().Be("Hi");
    }

    [Theory]
    [InlineData("{}", "$: required property 'greeting' is missing.")]
    [InlineData("""{ "greeting": 5 }""", "$.greeting: expected type string.")]
    [InlineData("""{ "greeting": "Hi", "volume": 11 }""", "$.volume: no value is allowed here.")]
    public async Task ActivateAsync_Should_NotLoadExtension_When_SettingsDoNotMatchSchemaOfManifest(string settings, string error)
    {
        AddExtension("sample");
        var options = CreateOptions($$"""{ "extensions": { "sample": { "settings": {{settings}} } } }""");
        await using var manager = CreateManager(options, Discover("sample", greetingSchema));

        await manager.ActivateAsync(Services, TestContext.Current.CancellationToken);

        var status = manager.Extensions.Should().ContainSingle().Which;

        status.State.Should().Be(ExtensionState.Failed);
        status.Detail.Should().Be($"The configuration is invalid: {error}");
        Loader.LoadedIds.Should().BeEmpty();
    }

    [Fact]
    public async Task ActivateAsync_Should_NotLoadExtension_When_SchemaOfManifestIsNotSupported()
    {
        AddExtension("sample");
        await using var manager = CreateManager(null, Discover("sample", """{ "type": "text" }"""));

        await manager.ActivateAsync(Services, TestContext.Current.CancellationToken);

        var status = manager.Extensions.Should().ContainSingle().Which;

        status.State.Should().Be(ExtensionState.Failed);
        status.Detail.Should().Be("The configuration schema of the manifest is not supported: Unsupported schema type 'text'.");
        Loader.LoadedIds.Should().BeEmpty();
    }

    [Fact]
    public async Task ActivateAsync_Should_ReportReasonOfLoader_When_ExtensionCannotBeLoaded()
    {
        Loader.Add("sample", () => throw new ExtensionException("The assembly 'Sample.Extension.dll' was not found in the extension directory."));
        await using var manager = CreateManager(null, Discover("sample"));

        await manager.ActivateAsync(Services, TestContext.Current.CancellationToken);

        var status = manager.Extensions.Should().ContainSingle().Which;

        status.State.Should().Be(ExtensionState.Failed);
        status.Detail.Should().Be("The assembly 'Sample.Extension.dll' was not found in the extension directory.");
        EventsOf(AgentEventKind.ExtensionFailed).Should().Equal(
            "Extension 'sample': The assembly 'Sample.Extension.dll' was not found in the extension directory.");
    }

    [Fact]
    public async Task ActivateAsync_Should_ReportFailure_When_LoadingFailsUnexpectedly()
    {
        Loader.Add("sample", () => throw new IOException("The disk is offline."));
        await using var manager = CreateManager(null, Discover("sample"));

        await manager.ActivateAsync(Services, TestContext.Current.CancellationToken);

        manager.Extensions.Should().ContainSingle().Which.Detail.Should().Be("The extension failed to start: The disk is offline.");
    }

    [Fact]
    public async Task ActivateAsync_Should_ReportFailure_AndReleaseCode_When_ExtensionThrows()
    {
        var extension = new FakeExtension { OnActivate = (_, _) => throw new InvalidOperationException("boom") };
        var loaded = new StubLoadedExtension(extension);
        Loader.Add("sample", loaded);
        await using var manager = CreateManager(null, Discover("sample"));

        await manager.ActivateAsync(Services, TestContext.Current.CancellationToken);

        var status = manager.Extensions.Should().ContainSingle().Which;

        status.State.Should().Be(ExtensionState.Failed);
        status.Detail.Should().Be("The extension failed to start: boom");
        manager.Tools.Should().BeEmpty();
        loaded.DisposeCount.Should().Be(1);

        // An extension that did not start is not asked to stop.
        extension.DeactivationCount.Should().Be(0);
    }

    [Fact]
    public async Task ActivateAsync_Should_ReportFailure_AndReleaseCode_When_ExtensionDoesNotRespond()
    {
        var started = new TaskCompletionSource();
        var never = new TaskCompletionSource<ExtensionContributions>();
        var loaded = new StubLoadedExtension(new FakeExtension
        {
            OnActivate = (_, _) =>
            {
                started.SetResult();

                return never.Task;
            }
        });
        Loader.Add("sample", loaded);
        await using var manager = CreateManager(null, Discover("sample"));
        var activation = manager.ActivateAsync(Services, TestContext.Current.CancellationToken);
        await started.Task;

        Time.Advance(ExtensionOptions.DefaultHookTimeout);
        await activation;

        var status = manager.Extensions.Should().ContainSingle().Which;

        status.State.Should().Be(ExtensionState.Failed);
        status.Detail.Should().Be("The extension failed to start: The extension did not respond within 30 seconds.");
        loaded.DisposeCount.Should().Be(1);
    }

    [Fact]
    public async Task ActivateAsync_Should_ReleaseCode_When_LoadingFinishesAfterTheTimeLimit()
    {
        using var release = new ManualResetEventSlim();
        var loading = new TaskCompletionSource();
        var released = new TaskCompletionSource();
        var loaded = Substitute.For<ILoadedExtension>();
        loaded.When(extension => extension.Dispose()).Do(_ => released.SetResult());
        Loader.Add("sample", () =>
        {
            loading.SetResult();
            release.Wait();

            return loaded;
        });
        await using var manager = CreateManager(null, Discover("sample"));
        var activation = manager.ActivateAsync(Services, TestContext.Current.CancellationToken);
        await loading.Task;

        Time.Advance(ExtensionOptions.DefaultHookTimeout);
        await activation;

        manager.Extensions.Should().ContainSingle().Which.Detail.Should().Be(
            "The extension failed to start: The extension did not respond within 30 seconds.");

        // The loader finishes after the manager stopped waiting. Nobody uses that code any more, so it is released at once.
        release.Set();
        await released.Task;
    }

    [Fact]
    public async Task ActivateAsync_Should_StartOtherExtensions_When_OneExtensionFails()
    {
        Loader.Add("broken", new StubLoadedExtension(new FakeExtension { OnActivate = (_, _) => throw new InvalidOperationException("boom") }));
        AddExtension("sample", tools: [new StubTool("sample__read")]);
        await using var manager = CreateManager(null, Discover("broken"), Discover("sample"));

        await manager.ActivateAsync(Services, TestContext.Current.CancellationToken);

        manager.Extensions.Select(status => (status.Id, status.State)).Should().Equal(
            ("broken", ExtensionState.Failed),
            ("sample", ExtensionState.Active));
        manager.Tools.Select(tool => tool.Definition.Name).Should().Equal("sample__read");
    }

    [Fact]
    public async Task ActivateAsync_Should_ReleaseExtension_When_CallerCancelsDuringItsStart()
    {
        using var source = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var (first, firstLoaded) = AddExtension("first", tools: [new StubTool("first__read")]);
        var second = new FakeExtension
        {
            OnActivate = async (_, token) =>
            {
                await source.CancelAsync();
                await Task.Delay(Timeout.Infinite, token);

                return ExtensionContributions.None;
            }
        };
        var secondLoaded = new StubLoadedExtension(second);
        Loader.Add("second", secondLoaded);
        AddExtension("third");
        var manager = CreateManager(null, Discover("first"), Discover("second"), Discover("third"));

        var act = () => manager.ActivateAsync(Services, source.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
        Loader.LoadedIds.Should().Equal("first", "second");
        secondLoaded.DisposeCount.Should().Be(1);
        second.DeactivationCount.Should().Be(0);
        manager.Extensions.Select(status => (status.Id, status.State)).Should().Equal(("first", ExtensionState.Active));

        // Disposing the manager stops the extension that was started before the cancellation.
        await manager.DisposeAsync();
        first.DeactivationCount.Should().Be(1);
        firstLoaded.DisposeCount.Should().Be(1);
    }

    [Fact]
    public async Task ActivateAsync_Should_ReportCancellation_When_ExtensionFailsWhileCallerCancels()
    {
        using var source = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var loaded = new StubLoadedExtension(new FakeExtension
        {
            OnActivate = (_, _) =>
            {
                source.Cancel();

                throw new InvalidOperationException("boom");
            }
        });
        Loader.Add("sample", loaded);
        await using var manager = CreateManager(null, Discover("sample"));

        var act = () => manager.ActivateAsync(Services, source.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
        manager.Extensions.Should().BeEmpty();
        loaded.DisposeCount.Should().Be(1);
    }

    [Fact]
    public async Task ActivateAsync_Should_Throw_When_ExtensionsWereAlreadyActivated()
    {
        await using var manager = CreateManager(new StubExtensionScanner());
        await manager.ActivateAsync(Services, TestContext.Current.CancellationToken);

        var act = () => manager.ActivateAsync(Services, TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("The extensions were already activated.");
    }

    [Fact]
    public async Task ActivateAsync_Should_Throw_When_ServicesAreUnusable()
    {
        await using var manager = CreateManager(new StubExtensionScanner());

        var withoutServices = () => manager.ActivateAsync(null!, TestContext.Current.CancellationToken);
        var withoutWorkspace = () => manager.ActivateAsync(Services with { WorkspaceRoot = " " }, TestContext.Current.CancellationToken);

        await withoutServices.Should().ThrowAsync<ArgumentNullException>();
        await withoutWorkspace.Should().ThrowAsync<ArgumentException>();
    }
}
