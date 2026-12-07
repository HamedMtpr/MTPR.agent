using System.Runtime.Loader;
using MTPR.Agent.Core.Executors;
using MTPR.Agent.Core.Extensions;
using MTPR.Agent.Core.Factories;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Models.Extensions;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Parsers;
using MTPR.Agent.Core.Policies;
using MTPR.Agent.Core.Registries;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Validators;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Extensions;

/// <summary>
/// Runs the extension system as a host composes it: extensions are installed on disk, discovered by their manifest,
/// loaded from their assemblies, and their tools are called through the tool registry and the tool executor of the agent.
/// </summary>
public sealed class ExtensionIntegrationTests : IntegrationTest, IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "mtpr-extensions-" + Guid.NewGuid().ToString("N"));
    private readonly SpyAgentLogger logger = new();

    public ExtensionIntegrationTests()
    {
        Directory.CreateDirectory(workspace);
    }

    private string workspace => Path.Combine(root, "workspace");

    private string extensions => Path.Combine(root, "extensions");

    public void Dispose()
    {
        Directory.Delete(root, recursive: true);
    }

    [Fact]
    public async Task InstalledExtension_AddsToolAndContext_WithoutChangingTheCore()
    {
        ExtensionTestData.InstallExtension(extensions, "sample", ExtensionSources.Greeter);
        await using var manager = await activateAsync("""{ "extensions": { "sample": { "settings": { "greeting": "Salam" } } } }""");
        var registry = createRegistry(manager);
        var executor = new ToolExecutor(registry, new JsonSchemaValidator());

        var greeted = await executor.ExecuteAsync(call("sample__greet", """{ "name": "Ada" }"""), TestContext.Current.CancellationToken);
        var rejected = await executor.ExecuteAsync(call("sample__greet", """{ "person": "Ada" }"""), TestContext.Current.CancellationToken);
        var context = await manager.GetContextAsync(new("Greet Ada."), TestContext.Current.CancellationToken);

        // The extension received its settings, and the agent validates the arguments against the schema of the extension tool.
        greeted.Should().Be(new ToolResult("call-1", ToolStatus.Succeeded, "Salam, Ada!"));
        rejected.Status.Should().Be(ToolStatus.Failed);
        rejected.Content.Should().StartWith("Invalid arguments:").And.Contain("required property 'name' is missing");
        context.Should().Equal(new ExtensionContextSection(
            "sample",
            "Greetings",
            "Call sample__greet to greet a person. Task: Greet Ada."));
        registry.Definitions.Select(definition => definition.Name).Should().Contain("read_file").And.EndWith("sample__greet");
        manager.Extensions.Should().BeEquivalentTo(
        [
            new ExtensionStatus(
                "sample",
                "1.0.0",
                Path.Combine(extensions, "sample"),
                ExtensionState.Active,
                "Activated with 1 tool(s) and 1 context provider(s).",
                ["sample__greet"])
        ]);
    }

    [Fact]
    public async Task UnusableExtensions_AreReported_AndDoNotStopTheOthers()
    {
        ExtensionTestData.InstallManifest(extensions, "broken_manifest", "{ not json");
        ExtensionTestData.InstallManifest(extensions, "missing_assembly", ExtensionTestData.CreateManifestJson("missing_assembly"));
        ExtensionTestData.InstallExtension(extensions, "faulty", ExtensionSources.Faulty);
        ExtensionTestData.InstallExtension(extensions, "disabled", ExtensionSources.Greeter);
        ExtensionTestData.InstallExtension(extensions, "sample", ExtensionSources.Greeter);
        await using var manager = await activateAsync("""{ "extensions": { "disabled": { "enabled": false } } }""");
        var executor = new ToolExecutor(createRegistry(manager), new JsonSchemaValidator());

        var greeted = await executor.ExecuteAsync(call("sample__greet", """{ "name": "Ada" }"""), TestContext.Current.CancellationToken);

        greeted.Should().Be(new ToolResult("call-1", ToolStatus.Succeeded, "Hello, Ada!"));
        manager.Extensions.Select(status => (status.Id, status.State)).Should().Equal(
            ("broken_manifest", ExtensionState.Failed),
            ("disabled", ExtensionState.Disabled),
            ("faulty", ExtensionState.Failed),
            ("missing_assembly", ExtensionState.Failed),
            ("sample", ExtensionState.Active));
        manager.Extensions.Select(status => status.Detail).Should().SatisfyRespectively(
            detail => detail.Should().StartWith("The manifest is not valid JSON:"),
            detail => detail.Should().Be("Disabled by the configuration."),
            detail => detail.Should().Be("The extension failed to start: The sample extension cannot start."),
            detail => detail.Should().Be("The assembly 'Sample.Extension.dll' was not found in the extension directory."),
            detail => detail.Should().Be("Activated with 1 tool(s) and 1 context provider(s)."));
        manager.Tools.Select(tool => tool.Definition.Name).Should().Equal("sample__greet");
        logger.Events.Count(agentEvent => agentEvent.Kind == AgentEventKind.ExtensionFailed).Should().Be(3);
    }

    [Fact]
    public async Task InstalledExtensions_UseTheLibraryVersionTheyBroughtAlong()
    {
        ExtensionTestData.InstallExtension(extensions, "first", ExtensionSources.DependencyUser, libraryVersion: "1.0");
        ExtensionTestData.InstallExtension(extensions, "second", ExtensionSources.DependencyUser, libraryVersion: "2.0");
        await using var manager = await activateAsync();
        var executor = new ToolExecutor(createRegistry(manager), new JsonSchemaValidator());

        var first = await executor.ExecuteAsync(call("first__version", "{}"), TestContext.Current.CancellationToken);
        var second = await executor.ExecuteAsync(call("second__version", "{}"), TestContext.Current.CancellationToken);

        first.Content.Should().Be("1.0");
        second.Content.Should().Be("2.0");
    }

    [Fact]
    public async Task ExtensionInsideWorkspace_IsNotLoaded()
    {
        ExtensionTestData.InstallExtension(Path.Combine(workspace, ".extensions"), "inside_workspace", ExtensionSources.Greeter);
        var options = new ExtensionOptions([Path.Combine(workspace, ".extensions")]);
        await using var manager = ExtensionManagerFactory.Create(options, logger);

        await manager.ActivateAsync(createServices(), TestContext.Current.CancellationToken);

        var status = manager.Extensions.Should().ContainSingle().Which;

        // A workspace can be changed by the agent, so nothing in it is ever loaded as code of the agent.
        status.State.Should().Be(ExtensionState.Failed);
        status.Detail.Should().StartWith("The extension directory is inside the workspace.");
        manager.Tools.Should().BeEmpty();
        AssemblyLoadContext.All.Select(context => context.Name).Should().NotContain("extension:inside_workspace");
    }

    [Fact]
    public async Task ExtensionWithEntryAssemblyInsideWorkspace_IsNotLoaded()
    {
        var installed = ExtensionTestData.InstallExtension(extensions, "around_workspace", ExtensionSources.Greeter);
        var nestedWorkspace = Directory.CreateDirectory(Path.Combine(installed.Directory, "workspace")).FullName;
        var manifest = ExtensionTestData.CreateManifestJson("around_workspace", assembly: $"workspace/{ExtensionTestData.AssemblyName}");

        File.Move(Path.Combine(installed.Directory, ExtensionTestData.AssemblyName), Path.Combine(nestedWorkspace, ExtensionTestData.AssemblyName));
        ExtensionTestData.InstallManifest(extensions, "around_workspace", manifest);
        await using var manager = ExtensionManagerFactory.Create(new ExtensionOptions([extensions]), logger);

        await manager.ActivateAsync(createServices() with { WorkspaceRoot = nestedWorkspace }, TestContext.Current.CancellationToken);

        var status = manager.Extensions.Should().ContainSingle().Which;

        // The extension directory is outside the workspace, but the assembly that its manifest names can be changed by the agent.
        status.State.Should().Be(ExtensionState.Failed);
        status.Detail.Should().StartWith("The entry assembly of the extension is inside the workspace.");
        AssemblyLoadContext.All.Select(context => context.Name).Should().NotContain("extension:around_workspace");
    }

    [Fact]
    public async Task DisposedManager_ReleasesCodeOfExtensions_WhileTheAgentStillHoldsTheirTools()
    {
        ExtensionTestData.InstallExtension(extensions, "unload_probe", ExtensionSources.DependencyUser, libraryVersion: "1.0");

        var (registry, context) = await activateCallAndDisposeAsync();

        // This method may be resumed on the stack of the call that stopped the extension, which still refers to its code.
        // Yielding continues on a stack of its own, so that only the agent holds on to the tools.
        await Task.Yield();

        var unloaded = ExtensionTestData.WaitUntilCollected(context);
        var executor = new ToolExecutor(registry, new JsonSchemaValidator());
        var result = await executor.ExecuteAsync(call("unload_probe__version", "{}"), TestContext.Current.CancellationToken);

        // The registry of the agent still lists the tool, but the code of the extension is gone and the tool rejects calls.
        unloaded.Should().BeTrue();
        result.Should().Be(new ToolResult("call-1", ToolStatus.Failed, "The extension 'unload_probe' is no longer active."));
    }

    private async Task<(ToolRegistry Registry, WeakReference Context)> activateCallAndDisposeAsync()
    {
        var manager = await activateAsync();
        var registry = createRegistry(manager);
        var executor = new ToolExecutor(registry, new JsonSchemaValidator());
        var result = await executor.ExecuteAsync(call("unload_probe__version", "{}"), TestContext.Current.CancellationToken);
        var context = new WeakReference(AssemblyLoadContext.All.Single(candidate => candidate.Name == "extension:unload_probe"));

        result.Content.Should().Be("1.0");

        await manager.DisposeAsync();

        return (registry, context);
    }

    private async Task<ExtensionManager> activateAsync(string configuration = "{}")
    {
        var options = new ExtensionOptions([extensions], new ExtensionConfigurationParser(new JsonSchemaValidator()).Parse(configuration));
        var manager = ExtensionManagerFactory.Create(options, logger);

        await manager.ActivateAsync(createServices(), TestContext.Current.CancellationToken);

        return manager;
    }

    private ExtensionServices createServices() =>
        new(workspace, new StubCommandRunner(), new CommandAllowListPolicy(["git"]), new StubApprovalService(approved: true));

    private ToolRegistry createRegistry(ExtensionManager manager) =>
        AgentToolRegistryFactory.Create(
            workspace,
            new StubCommandRunner(),
            new CommandAllowListPolicy(["git"]),
            new StubApprovalService(approved: true),
            extensions: manager);

    private static ToolCall call(string name, string arguments) =>
        new("call-1", name, JsonTestData.Parse(arguments));
}
