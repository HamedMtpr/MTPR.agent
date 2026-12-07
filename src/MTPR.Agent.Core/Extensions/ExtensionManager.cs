using System.Text.Json;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Agents;
using MTPR.Agent.Core.Abstractions.Extensions;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Models.Extensions;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Paths;
using MTPR.Agent.Core.Policies;
using MTPR.Agent.Core.Tools;
using MTPR.Agent.Core.Validators;

namespace MTPR.Agent.Core.Extensions;

/// <summary>
/// Discovers, starts and stops extensions. A failure of one extension is recorded for that extension only:
/// the agent and the other extensions keep working. The manager is not thread-safe;
/// activation and disposal must not overlap each other or any other call.
/// </summary>
/// <param name="scanner">Finds the installed extensions.</param>
/// <param name="loader">Loads the code of an extension.</param>
/// <param name="validator">Validates the settings of an extension and the schemas of its tools.</param>
/// <param name="logger">Receives the lifecycle events of the extensions.</param>
/// <param name="options">Decides which extensions are started and how much they may contribute.</param>
public sealed class ExtensionManager(
    IExtensionScanner scanner,
    IExtensionLoader loader,
    IJsonSchemaValidator validator,
    IAgentLogger logger,
    ExtensionOptions options) : IExtensionCatalog, IAsyncDisposable
{
    private readonly List<ActiveExtension> activeExtensions = [];
    private readonly List<ExtensionStatus> statuses = [];
    private bool activated;

    /// <summary>
    /// Gets the state of every extension that was found: first the extensions whose manifest was rejected, then the others in discovery order.
    /// </summary>
    public IReadOnlyList<ExtensionStatus> Extensions => [.. statuses];

    /// <inheritdoc />
    public IReadOnlyList<ITool> Tools => [.. activeExtensions.SelectMany(extension => extension.Tools)];

    /// <inheritdoc />
    public IReadOnlySet<string> WorkspaceChangingTools =>
        activeExtensions.SelectMany(extension => extension.WorkspaceChangingTools).ToHashSet(StringComparer.Ordinal);

    /// <summary>
    /// Discovers the installed extensions and starts every extension that is enabled and valid.
    /// An extension that cannot be started is reported in <see cref="Extensions"/> and does not stop the others.
    /// </summary>
    /// <param name="services">The host services that the extensions receive.</param>
    /// <param name="cancellationToken">
    /// Token used to cancel the activation. Dispose the manager afterwards to stop the extensions that were already started.
    /// </param>
    /// <returns>A task that completes when every extension was started or reported.</returns>
    /// <exception cref="InvalidOperationException">The extensions were already activated.</exception>
    public async Task ActivateAsync(ExtensionServices services, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(services.WorkspaceRoot);

        if (activated)
        {
            throw new InvalidOperationException("The extensions were already activated.");
        }

        activated = true;

        var scan = await scanAsync(cancellationToken);

        foreach (var rejected in scan.Rejected)
        {
            var name = Path.GetFileName(rejected.Directory);

            statuses.Add(new(name, string.Empty, rejected.Directory, ExtensionState.Failed, rejected.Reason, []));
            log(AgentEventKind.ExtensionFailed, name, rejected.Reason);
        }

        foreach (var extension in scan.Extensions)
        {
            await activateAsync(extension, services, cancellationToken);
        }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ExtensionContextSection>> GetContextAsync(ContextRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var sections = await new ExtensionContextCollector(options, log).CollectAsync(activeExtensions, request, cancellationToken);

        if (sections.Count > 0)
        {
            logger.Log(new(
                AgentEventKind.ExtensionContextProvided,
                0,
                string.Join("; ", sections.Select(section => $"{section.ExtensionId}: {section.Title} ({section.Content.Length} characters)"))));
        }

        return sections;
    }

    /// <summary>
    /// Stops the active extensions in the reverse order of their start and releases their code.
    /// The tools of a stopped extension reject further calls.
    /// </summary>
    /// <returns>A task that completes when every extension was stopped.</returns>
    public async ValueTask DisposeAsync()
    {
        for (var index = activeExtensions.Count - 1; index >= 0; index--)
        {
            var extension = activeExtensions[index];

            foreach (var tool in extension.Tools)
            {
                tool.Release();
            }

            var error = await stopAsync(extension.Loaded, deactivate: true);
            var detail = error is null ? "Deactivated." : $"Deactivated with an error: {error}";

            statuses[extension.StatusIndex] = statuses[extension.StatusIndex] with { State = ExtensionState.Deactivated, Detail = detail };
            log(error is null ? AgentEventKind.ExtensionDeactivated : AgentEventKind.ExtensionFailed, extension.Manifest.Id, detail);
        }

        activeExtensions.Clear();
    }

    private async Task<ExtensionScanResult> scanAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await scanner.ScanAsync(options.Directories, cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.Log(new(AgentEventKind.ExtensionFailed, 0, $"The extensions could not be discovered: {exception.Message}"));

            return new([], []);
        }
    }

    private async Task activateAsync(DiscoveredExtension discovered, ExtensionServices services, CancellationToken cancellationToken)
    {
        var manifest = discovered.Manifest;
        var configuration = options.GetConfiguration(manifest.Id);

        if (!configuration.Enabled)
        {
            report(discovered, ExtensionState.Disabled, AgentEventKind.ExtensionDisabled, "Disabled by the configuration.", []);

            return;
        }

        ILoadedExtension? loaded = null;
        var started = false;

        try
        {
            ensureAllowed(discovered, configuration, services);

            loaded = await invokeAsync(token => Task.FromResult(load(discovered, token)), cancellationToken);

            var extension = loaded.Extension;
            var context = createContext(discovered, configuration, services);
            var contributions = await invokeAsync(token => extension.ActivateAsync(context, token), cancellationToken);

            started = true;

            var active = await invokeAsync(_ => Task.FromResult(bind(manifest, loaded, contributions)), cancellationToken);
            var tools = active.Tools.Select(tool => tool.Definition.Name).ToList();

            activeExtensions.Add(active);
            report(
                discovered,
                ExtensionState.Active,
                AgentEventKind.ExtensionActivated,
                $"Activated with {tools.Count} tool(s) and {active.ContextProviders.Count} context provider(s).",
                tools);
        }
        catch (Exception exception)
        {
            await stopAsync(loaded, started);
            cancellationToken.ThrowIfCancellationRequested();

            var detail = exception is ExtensionException ? exception.Message : $"The extension failed to start: {exception.Message}";

            report(discovered, ExtensionState.Failed, AgentEventKind.ExtensionFailed, detail, []);
        }
    }

    // Loads the code of an extension. When the manager stopped waiting in the meantime, nobody else would release the code,
    // so it is released here.
    private ILoadedExtension load(DiscoveredExtension discovered, CancellationToken cancellationToken)
    {
        var loaded = loader.Load(discovered);

        if (cancellationToken.IsCancellationRequested)
        {
            loaded.Dispose();

            throw new OperationCanceledException(cancellationToken);
        }

        return loaded;
    }

    private void ensureAllowed(DiscoveredExtension discovered, ExtensionConfiguration configuration, ExtensionServices services)
    {
        if (RepositoryPath.IsInside(services.WorkspaceRoot, discovered.Directory))
        {
            throw new ExtensionException(
                "The extension directory is inside the workspace. Extensions are not loaded from a location that the agent can change.");
        }

        // The workspace may lie inside the extension directory, and the manifest may then point into the workspace.
        if (RepositoryPath.IsInside(services.WorkspaceRoot, Path.Combine(discovered.Directory, discovered.Manifest.Assembly)))
        {
            throw new ExtensionException(
                "The entry assembly of the extension is inside the workspace. Extensions are not loaded from a location that the agent can change.");
        }

        if (discovered.Manifest.ConfigurationSchema is not { } schema)
        {
            return;
        }

        var validation = validate(schema, configuration.Settings, "The configuration schema of the manifest is not supported");

        if (!validation.IsValid)
        {
            throw new ExtensionException($"The configuration is invalid: {string.Join(" ", validation.Errors)}");
        }
    }

    private SchemaValidationResult validate(JsonElement schema, JsonElement instance, string failure)
    {
        try
        {
            return validator.Validate(schema, instance);
        }
        catch (Exception exception)
        {
            throw new ExtensionException($"{failure}: {exception.Message}", exception);
        }
    }

    private static ExtensionContext createContext(
        DiscoveredExtension discovered,
        ExtensionConfiguration configuration,
        ExtensionServices services) =>
        new(
            discovered.Manifest,
            discovered.Directory,
            services.WorkspaceRoot,
            configuration.Settings,
            new WorkspacePathPolicy(services.WorkspaceRoot),
            new ExtensionApprovalService(services.ApprovalService, discovered.Manifest.Id),
            services.CommandRunner,
            services.CommandPolicy);

    private ActiveExtension bind(ExtensionManifest manifest, ILoadedExtension loaded, ExtensionContributions? contributions)
    {
        if (contributions?.Tools is null || contributions.ContextProviders is null)
        {
            throw new ExtensionException("The extension returned no contributions.");
        }

        List<ExtensionTool> tools = [];
        List<string> workspaceChangingTools = [];

        foreach (var tool in contributions.Tools)
        {
            var definition = describe(manifest, tool, tools);

            tools.Add(new(manifest.Id, tool, definition, options.ToolTimeout, options.TimeProvider));

            if (tool is IWorkspaceChangingTool)
            {
                workspaceChangingTools.Add(definition.Name);
            }
        }

        if (contributions.ContextProviders.Any(provider => provider is null))
        {
            throw new ExtensionException("The extension returned a context provider that is null.");
        }

        return new(manifest, loaded, tools, workspaceChangingTools, [.. contributions.ContextProviders], statuses.Count);
    }

    // Checks the definition of a contributed tool and returns the copy that the agent uses from now on,
    // so that the extension cannot change the name or the schema of a tool after it was accepted.
    private ToolDefinition describe(ExtensionManifest manifest, ITool? tool, List<ExtensionTool> accepted)
    {
        var definition = tool?.Definition ?? throw new ExtensionException("The extension returned a tool without a definition.");
        var name = definition.Name;

        if (!ExtensionNameValidator.IsValidToolName(manifest.Id, name))
        {
            throw new ExtensionException(
                $"The tool name '{name}' is not valid. Tool names of this extension start with '{manifest.Id}{ExtensionNameValidator.ToolNamespaceSeparator}', followed by lower-case words that are separated by single underscores, and have at most {ExtensionNameValidator.MaxToolNameLength} characters.");
        }

        if (accepted.Any(existing => existing.Definition.Name == name))
        {
            throw new ExtensionException($"The tool '{name}' is contributed more than once.");
        }

        if (definition.ParametersSchema.ValueKind != JsonValueKind.Object)
        {
            throw new ExtensionException($"The parameters schema of the tool '{name}' must be a JSON object.");
        }

        var schema = definition.ParametersSchema.Clone();

        validate(schema, ExtensionConfiguration.Default.Settings, $"The parameters schema of the tool '{name}' is not supported");

        return new(name, definition.Description ?? string.Empty, schema);
    }

    // Asks a started extension to stop and releases its code. Both steps are attempted, and the first error is returned.
    private async Task<string?> stopAsync(ILoadedExtension? loaded, bool deactivate)
    {
        if (loaded is null)
        {
            return null;
        }

        string? error = null;

        if (deactivate)
        {
            try
            {
                await ExtensionInvoker.InvokeAsync(
                    loaded.Extension.DeactivateAsync,
                    options.HookTimeout,
                    options.TimeProvider,
                    CancellationToken.None);
            }
            catch (Exception exception)
            {
                error = exception.Message;
            }
        }

        try
        {
            loaded.Dispose();
        }
        catch (Exception exception)
        {
            error ??= exception.Message;
        }

        return error;
    }

    private Task<T> invokeAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken cancellationToken) =>
        ExtensionInvoker.InvokeAsync(action, options.HookTimeout, options.TimeProvider, cancellationToken);

    private void report(
        DiscoveredExtension discovered,
        ExtensionState state,
        AgentEventKind kind,
        string detail,
        IReadOnlyList<string> tools)
    {
        statuses.Add(new(discovered.Manifest.Id, discovered.Manifest.Version, discovered.Directory, state, detail, tools));
        log(kind, discovered.Manifest.Id, detail);
    }

    private void log(AgentEventKind kind, string extensionId, string message) =>
        logger.Log(new(kind, 0, $"Extension '{extensionId}': {message}"));
}
