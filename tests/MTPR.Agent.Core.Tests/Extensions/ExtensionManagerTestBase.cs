using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Extensions;
using MTPR.Agent.Core.Extensions;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Models.Extensions;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Parsers;
using MTPR.Agent.Core.Policies;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Validators;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Extensions;

/// <summary>
/// Runs the extension manager with extensions that live in memory, so that every lifecycle step can be made to fail.
/// </summary>
public abstract class ExtensionManagerTestBase : UnitTest
{
    protected static readonly string WorkspaceRoot = Path.Combine(Path.GetTempPath(), "mtpr-extension-tests", "workspace");

    protected static readonly string ExtensionsRoot = Path.Combine(Path.GetTempPath(), "mtpr-extension-tests", "extensions");

    protected SpyAgentLogger Logger { get; } = new();

    protected StubExtensionLoader Loader { get; } = new();

    protected RecordingApprovalService Approval { get; } = new();

    /// <summary>
    /// Gets the clock of the manager. No time limit passes unless a test advances it.
    /// </summary>
    protected ManualTimeProvider Time { get; } = new();

    protected ExtensionServices Services =>
        new(WorkspaceRoot, new StubCommandRunner(), new CommandAllowListPolicy(["dotnet"]), Approval);

    protected static DiscoveredExtension Discover(string id, string? configurationSchema = null) =>
        new(ExtensionTestData.CreateManifest(id, configurationSchema: configurationSchema), Path.Combine(ExtensionsRoot, id));

    protected ExtensionOptions CreateOptions(
        string? configuration = null,
        int maxContextCharactersPerExtension = ExtensionOptions.DefaultMaxContextCharactersPerExtension,
        int maxContextCharacters = ExtensionOptions.DefaultMaxContextCharacters) =>
        new(
            [ExtensionsRoot],
            configuration is null ? null : new ExtensionConfigurationParser(new JsonSchemaValidator()).Parse(configuration),
            maxContextCharactersPerExtension: maxContextCharactersPerExtension,
            maxContextCharacters: maxContextCharacters,
            timeProvider: Time);

    protected ExtensionManager CreateManager(ExtensionOptions? options, params DiscoveredExtension[] extensions) =>
        CreateManager(new StubExtensionScanner(extensions), options);

    protected ExtensionManager CreateManager(IExtensionScanner scanner, ExtensionOptions? options = null) =>
        new(scanner, Loader, new JsonSchemaValidator(), Logger, options ?? CreateOptions());

    /// <summary>
    /// Registers an extension that contributes the given tools and context providers when it is started.
    /// </summary>
    protected (FakeExtension Extension, StubLoadedExtension Loaded) AddExtension(
        string id,
        IReadOnlyList<ITool>? tools = null,
        IReadOnlyList<IContextProvider>? contextProviders = null)
    {
        var extension = new FakeExtension
        {
            OnActivate = (_, _) => Task.FromResult(new ExtensionContributions(tools ?? [], contextProviders ?? []))
        };
        var loaded = new StubLoadedExtension(extension);

        Loader.Add(id, loaded);

        return (extension, loaded);
    }

    /// <summary>
    /// Starts one extension whose activation is the given function, and returns the manager.
    /// </summary>
    protected async Task<ExtensionManager> ActivateAsync(
        Func<ExtensionContext, CancellationToken, Task<ExtensionContributions>> activate,
        ExtensionOptions? options = null)
    {
        Loader.Add("sample", new StubLoadedExtension(new FakeExtension { OnActivate = activate }));

        var manager = CreateManager(options, Discover("sample"));

        await manager.ActivateAsync(Services, TestContext.Current.CancellationToken);

        return manager;
    }

    protected IReadOnlyList<string> EventsOf(AgentEventKind kind) =>
        [.. Logger.Events.Where(agentEvent => agentEvent.Kind == kind).Select(agentEvent => agentEvent.Message)];
}
