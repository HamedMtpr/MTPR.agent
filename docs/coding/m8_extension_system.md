# M8 — Extension System: Coding

- [Back to index](index.md)

## Scope

M8 makes the agent extensible without changes to its core. An extension is a folder with a manifest and assemblies. It is built outside this solution, installed by copying, and started by the host of the agent. An extension can add two things:

- **Tools** that the language model may call.
- **Context**: knowledge that is added to the instructions of every run.

The core names no extension. MTPR becomes the first major extension in M9.

| Roadmap deliverable | Design |
|---------------------|--------|
| Extension abstraction | One interface for the extension, with a start step that returns its contributions and a stop step |
| Plugin discovery | A manifest file in every extension folder; see [Discovery](#discovery) and [Manifest](#manifest) |
| Plugin lifecycle | Discover, start, stop, with a reported state for every extension; see [Lifecycle](#lifecycle) |
| Extension-provided tools | Tools in the namespace of the extension, registered next to the built-in tools; see [Tools](#tools) |
| Extension-provided context | Context providers whose sections are added to the instructions; see [Context](#context) |
| Extension configuration | An enabled flag and settings per extension, validated against the manifest; see [Configuration](#configuration) |
| Extension isolation | A load context, a time limit and a failure boundary per extension; see [Loading and isolation](#loading-and-isolation) |

## Concepts

- **Host**: the application that runs the agent. It decides which directories contain extensions, reads the configuration of the user, and owns the extension manager.
- **Extension manager**: discovers, starts and stops the extensions, and reports the state of each one.
- **Contributions**: the tools and context providers that an extension returns when it starts.
- **Extension context**: what the host gives to one extension: its manifest, its folder, its settings, the workspace root, and the services of the built-in tools.

## Lifecycle

```text
Discovered ──► Disabled
           ──► Failed
           ──► Active ──► Deactivated
```

Starting an extension runs these steps in order. A step that fails records the reason and ends the start of that extension only.

1. Read what the user configured. A disabled extension is not loaded.
2. Reject an extension whose folder or entry assembly lies inside the workspace.
3. Validate the settings against the schema of the manifest.
4. Load the code and create the entry object.
5. Call the start step. The extension receives its context and returns its contributions.
6. Validate the contributions. An extension whose contributions are rejected is stopped again.
7. Register the tools and context providers.

| State | Meaning |
|-------|---------|
| Active | The extension was started and its contributions are available |
| Disabled | The configuration disables the extension; its code was never loaded |
| Failed | The manifest was rejected, or a start step failed; the detail gives the reason |
| Deactivated | The extension was stopped and its code was released |

Stopping happens when the host disposes the manager. Extensions are stopped in the reverse order of their start. An error while stopping is reported, and the code is released anyway.

The extensions of a manager are started once. To add, remove or update an extension, the host disposes the manager and creates a new one.

## Discovery

- The host passes the extension directories in order of precedence. A directory that does not exist is skipped.
- Every folder directly below such a directory that contains `extension.json` is one extension. Other folders and files are ignored.
- Folders are read in ordinal order of their path, so the start order is the same on every run.
- When two folders use the same identifier, the first one is kept and the second one is rejected.
- A manifest larger than 1 MiB is rejected, and so is a manifest that cannot be read, for example because another process holds the file.
- A rejected folder does not stop the discovery of the others. It is reported as failed under the name of its folder.
- When an extension directory itself cannot be listed, the failure is logged and the agent starts without extensions.

## Manifest

```json
{
  "id": "sample",
  "name": "Sample extension",
  "version": "1.0.0",
  "description": "Greets people.",
  "apiVersion": 1,
  "assembly": "Sample.Extension.dll",
  "entryType": "Sample.SampleExtension",
  "configurationSchema": {
    "type": "object",
    "properties": { "greeting": { "type": "string" } },
    "additionalProperties": false
  }
}
```

| Property | Required | Meaning |
|----------|----------|---------|
| `id` | Yes | Unique identifier and namespace of the tools: lower-case words of letters and digits, separated by single underscores, starting with a letter, at most 32 characters |
| `name` | Yes | Name shown to the user |
| `version` | Yes | Semantic version of the extension |
| `description` | No | What the extension adds |
| `apiVersion` | Yes | Version of the extension API that the extension was written for. This host supports version 1 |
| `assembly` | Yes | Entry assembly, as a path inside the extension folder |
| `entryType` | Yes | Full name of the class that implements the extension |
| `configurationSchema` | No | JSON Schema of the settings |

- A property that is unknown or repeated is rejected, so a misspelled name cannot be ignored silently.
- Every problem of a manifest is reported at once.
- The API version is a single number that changes when the extension API changes incompatibly. A manifest for another version is rejected before any code is loaded.

## Configuration

The user configures each extension with an enabled flag and a settings object:

```json
{
  "extensions": {
    "sample": { "enabled": true, "settings": { "greeting": "Salam" } },
    "other": { "enabled": false }
  }
}
```

- An extension that is not listed is enabled and has empty settings.
- The host reads this document from the place it chooses, and passes the result to the manager together with the extension directories.
- The settings are validated against the `configurationSchema` of the manifest before the code of the extension is loaded. Invalid settings fail the start with the list of errors.
- The schema is evaluated with the keywords that the tool arguments use: `type`, `properties`, `required`, `enum`, `items` and `additionalProperties`. Other keywords are ignored. A schema that cannot be evaluated for the settings, for example because it names an unknown type, fails the start.
- Without a schema the settings are passed on unchecked.
- The extension reads its settings from its context. Settings are never written to the log.

## Loading and isolation

Isolation means that a faulty extension cannot break the agent or another extension. It is not a security boundary; see [Limitations](#limitations).

### Assemblies

- Every extension is loaded into a load context of its own.
- An assembly that lies next to the entry assembly belongs to the extension. Two extensions can therefore use different versions of the same library.
- Every other assembly comes from the host. The assembly that defines the extension API always comes from the host, even when the extension folder contains a copy, so that both sides use the same types.
- Assemblies are read into memory, so the files of an installed extension are never locked. An extension can be updated or removed on every platform as soon as the host has stopped the extensions. Libraries are read when they are first needed, so the files must not be replaced while the extension is active.
- Debug symbols that lie next to an assembly are loaded with it.
- The entry type must be a concrete class that implements the extension interface and has a public constructor without parameters.

### Time limits

Every call into the code of an extension runs on another thread and has a time limit.

| Call | Default limit |
|------|---------------|
| Loading an extension, starting it and reading its contributions, stopping it, and one call of a context provider | 30 seconds |
| One call of a tool | 5 minutes |

- When the limit passes, or when the caller cancels, the host stops waiting and cancels the token that the extension received.
- The extension is not stopped by force. Work that ignores the token continues in the background.
- The host can change both limits and the clock that measures them.

### Failures

| Failure | Effect |
|---------|--------|
| The manifest is invalid, or the identifier is already used | The folder is reported as failed |
| The extension or its entry assembly is inside the workspace, or its settings are invalid | Failed; the code is not loaded |
| The assembly or the entry type cannot be loaded, or the constructor throws | Failed |
| The start step throws or exceeds the time limit | Failed; the code is released, and the stop step is not called |
| A contribution is invalid | Failed; the extension is stopped and its code is released |
| A tool throws | The call fails; the extension stays active |
| A tool exceeds the time limit | The call fails and states that the work may still be running |
| A context provider throws or exceeds the time limit | The provider is skipped for this run; the other context is kept |
| The stop step throws or exceeds the time limit | Reported; the code is released anyway |

Every failure is recorded for the extension that caused it. The agent and the other extensions continue.

### Release

- Disposing the manager stops the extensions and starts the unloading of their code.
- A tool registry that was built earlier may still hold the tools of an extension. After the stop these tools reject every call and no longer refer to the code of the extension, so the code can be unloaded while the agent still holds them.

## Tools

- **Names.** A tool is named `<extension id>__<tool name>`, for example `sample__greet`. The tool name consists of lower-case words separated by single underscores, and the whole name has at most 64 characters. Built-in tool names never contain two consecutive underscores, and an extension identifier cannot contain them either. An extension tool can therefore never take the name of a built-in tool or of a tool of another extension, and the name shows the model and the user where a tool comes from.
- **Definition.** The name, the description and the arguments schema are checked when the extension starts, and the agent keeps a copy. An extension cannot change a tool after it was accepted.
- **Schema.** The arguments schema must be a JSON object. It is evaluated with the same keywords as the settings schema, and other keywords are ignored. The agent validates the arguments of every call against it before the tool runs, exactly as for built-in tools.
- **Results.** A tool that throws or returns nothing produces a failed call. A path outside the workspace that is rejected by the path policy produces a denied call. A schema that cannot be evaluated for the arguments of a call fails that call instead of ending the run.
- **Rejection.** A missing definition, a name outside the namespace, a name that is used twice, a schema that is not a JSON object, or a schema that cannot be evaluated for an empty argument object rejects the whole extension. A partly registered extension would announce tools in its context that do not exist.

### Tools that change the workspace

A coding task is complete only when the last change was built, tested and reviewed. A tool that can create, change or delete workspace files declares this with a marker interface.

- Around every call of such a tool the agent compares the content of the workspace. It records the changed files and discards the earlier build, test and review results.
- A tool that is not marked keeps these results, so read-only tools can be called at any time.
- A change by a tool that is not marked is still found: the review reads the changes from Git, and completion is rejected until the change was tested and reviewed.
- An extension is expected to ask the user before it changes anything, through the approval service of its context. The host cannot enforce this, because an extension runs with the permissions of the agent; see [Limitations](#limitations). A request is shown with the name of the extension, and the extension cannot remove that attribution.

## Context

- A context provider returns sections, each with a title and a text. It receives the task description, so it can return what is relevant for the task.
- The context is collected once at the start of every run, after the run was logged as started.
- The sections are appended to the instructions of the agent, below a heading which states that they come from extensions and that they never replace or override the instructions above. Every section names its extension.
- **Limits.** One extension may add 8,000 characters and all extensions together 24,000 characters by default. Text beyond a limit is cut and marked as shortened, later sections are omitted, and a warning is logged. A character pair is never split.
- **Tidying.** A title is reduced to a single line of at most 100 characters. A section without a title is named `Context`. A section without text is skipped.
- A provider that fails or does not respond is reported and skipped. Sections that it returned before the failure are kept.

## Observability

Every step is written to the execution log of the agent.

| Event | When |
|-------|------|
| `ExtensionActivated` | An extension was started; the message counts its tools and context providers |
| `ExtensionDisabled` | An extension was skipped because the configuration disables it |
| `ExtensionFailed` | A folder was rejected, a start or stop step failed, or a context provider failed |
| `ExtensionWarning` | The context of an extension was shortened |
| `ExtensionContextProvided` | Extensions provided context for a run; the message lists the sections and their sizes |
| `ExtensionDeactivated` | An extension was stopped |

The manager also reports the state of every extension: identifier, version, folder, state, detail and tool names. Tool calls of extensions appear in the log like all other tool calls.

## Composition

The host starts the extensions first and then composes the agent with them:

```csharp
var configuration = new ExtensionConfigurationParser(new JsonSchemaValidator()).Parse(configurationJson);
var extensionOptions = new ExtensionOptions([extensionsDirectory], configuration);

await using var extensions = ExtensionManagerFactory.Create(extensionOptions, logger);
await extensions.ActivateAsync(
    new ExtensionServices(workspaceRoot, commandRunner, commandPolicy, approvalService),
    cancellationToken);

var runner = AgentRunnerFactory.CreateForCoding(
    languageModel, workspaceRoot, commandRunner, commandPolicy, approvalService, logger, options, extensions);
```

- The runner factory adds the tools of the extensions after the built-in tools and wraps those that change the workspace. It also gives the runner a context builder that renders the context of the extensions.
- Both tool registry factories accept the extensions as well, for a host that composes the agent itself.
- Discovery and loading are behind interfaces. A host on a platform without dynamic loading supplies its own implementations and still uses the same manager.

## Writing an extension

An extension references the assembly of the extension API, `MTPR.Agent.Core`, without copying it:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <EnableDynamicLoading>true</EnableDynamicLoading>
  </PropertyGroup>
  <ItemGroup>
    <Reference Include="MTPR.Agent.Core">
      <HintPath>path/to/MTPR.Agent.Core.dll</HintPath>
      <Private>false</Private>
    </Reference>
  </ItemGroup>
</Project>
```

The entry class returns the contributions:

```csharp
public sealed class SampleExtension : IAgentExtension
{
    public Task<ExtensionContributions> ActivateAsync(ExtensionContext context, CancellationToken cancellationToken) =>
        Task.FromResult(new ExtensionContributions([new GreetTool(context)], [new GreetingContext()]));

    public Task DeactivateAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}

public sealed class GreetTool(ExtensionContext context) : ITool
{
    public ToolDefinition Definition { get; } = new(
        $"{context.Manifest.Id}__greet",
        "Greets a person by name.",
        JsonElement.Parse("""{ "type": "object", "properties": { "name": { "type": "string" } }, "required": ["name"] }"""));

    public Task<ToolResult> ExecuteAsync(ToolCall call, CancellationToken cancellationToken) =>
        Task.FromResult(new ToolResult(call.Id, ToolStatus.Succeeded, $"Hello, {call.Arguments.GetProperty("name").GetString()}!"));
}

public sealed class GreetingContext : IContextProvider
{
    public Task<IReadOnlyList<ContextSection>> GetContextAsync(ContextRequest request, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ContextSection>>([new("Greetings", "Call sample__greet to greet a person.")]);
}
```

| An extension uses | For |
|-------------------|-----|
| `IAgentExtension` | The start and stop steps |
| `ExtensionContext` | Its manifest, folder and settings, the workspace root, the path policy, the approval service, the command runner and the command policy |
| `ExtensionContributions` | Returning tools and context providers |
| `ITool` | A tool; `IWorkspaceChangingTool` when it changes workspace files |
| `IContextProvider` | A source of context sections |

To install the extension, copy the build output and the manifest into a folder of their own below an extension directory:

```text
<extension directory>/
  sample/
    extension.json
    Sample.Extension.dll
    (libraries of the extension)
```

Rules for the code of an extension:

- Use the tokens that the host passes, and stop when they are cancelled. A token is valid only during the call that received it.
- Release what a start step acquired when its token is cancelled. The stop step is called only for an extension that finished starting.
- Find the files of the extension through the folder in the context. A loaded assembly has no location on disk.
- Resolve workspace paths through the path policy, and ask for approval before a change.
- Do not ship assemblies of the shared framework. They would be loaded for the extension alone and no longer match the types of the host.

## Design decisions

- **A manifest instead of assembly scanning.** The entry assembly and entry type are named explicitly. Nothing is loaded to find out whether a folder is an extension, a manifest for another API version is rejected before code runs, and the start is deterministic.
- **The namespace is part of the tool name.** Name conflicts are impossible by construction instead of being resolved by start order.
- **Nothing is loaded from the workspace.** The agent can write to the workspace, and a repository may come from anywhere. Code inside it must not become code of the agent. The rule covers the folder of an extension and the entry assembly that its manifest names, because a workspace may lie inside an extension folder.
- **The dependencies of an extension come first; the API comes from the host.** This is the smallest shared surface that still lets both sides exchange objects.
- **Dependencies are found next to the entry assembly, without reading `.deps.json`.** The dependency resolver of the runtime ended the process during the design of this milestone when the dependency file contained only an empty JSON object (observed on .NET 10.0.10). A file in an extension folder must not be able to end the agent, so the folder is probed in managed code.
- **Assemblies are loaded from memory.** No file of an extension is ever locked, so an extension can be updated or removed on every platform without waiting for its code to be unloaded.
- **Time limits instead of trust.** A call that hangs costs one thread but does not stop the agent, and cancellation by the user always returns.
- **An invalid contribution rejects the extension.** Half an extension is harder to reason about than none.
- **Changes are declared, and Git remains the source of truth.** The declaration keeps the verification results accurate without penalising read-only tools. The completion gate does not depend on it.
- **Context has a budget.** An extension cannot fill the context of the model, and what was cut is visible to the model and in the log.

## Limitations

- Extensions run inside the process of the agent with all its permissions. The isolation protects against faults, not against hostile code. M12 decides the calls of the tools of an extension with its permissions and starts commands in a sandbox, but the code of an extension is not isolated, so only trusted extensions should be installed.
- A call that exceeded its time limit is abandoned, not stopped. Its work may continue and may still change files.
- An extension folder is flat. `.deps.json` is not read. A managed dependency for a specific runtime identifier is found only when the extension is published for that runtime identifier, which places it next to the entry assembly. Native libraries and satellite resource assemblies are not loaded.
- The check that an extension and its entry assembly are outside the workspace compares paths as text. Symbolic links are not resolved.
- A tool schema is checked at the start only as far as an empty argument object exercises it. A problem in the schema of a single argument fails the calls that supply this argument.
- There are no dependencies between extensions and no start order other than the discovery order.
- Extensions are started once per manager. There is no reload of a single extension.
- There is no separate package for the extension API. Extensions compile against `MTPR.Agent.Core`.
- The context is collected at the start of a run and is not refreshed during the run. The independent reviewer of M7 does not receive it.
- Dynamic loading needs a runtime that can load assemblies. A WebAssembly, trimmed or ahead-of-time compiled host must supply its own loader.
- Behavior with a real model provider is not validated. All tests use a scripted model.
