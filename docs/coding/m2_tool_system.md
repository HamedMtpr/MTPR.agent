# M2 — Tool System: Implementation Details

- [Back to index](index.md)

## Solution layout

All M2 code lives in `MTPR.Agent.Core`. No new projects or packages were added.

```text
src/MTPR.Agent.Core/
  Abstractions/
    IApprovalService.cs
    ICommandPolicy.cs
    ICommandRunner.cs
    IJsonSchemaValidator.cs
    IPathPolicy.cs
    ITool.cs
    IToolExecutor.cs
    IToolRegistry.cs
  Exceptions/
    PolicyViolationException.cs
  Executors/
    ToolExecutor.cs
  Models/
    CommandResult.cs
    SchemaValidationResult.cs
    ToolCall.cs
    ToolDefinition.cs
    ToolResult.cs
    ToolStatus.cs
  Policies/
    CommandAllowListPolicy.cs
    WorkspacePathPolicy.cs
  Registries/
    ToolRegistry.cs
  Runners/
    ProcessCommandRunner.cs
  Tools/
    GitTool.cs
    ListDirectoryTool.cs
    ReadFileTool.cs
    RunCommandTool.cs
    SearchFilesTool.cs
    ToolJson.cs
    WriteFileTool.cs
  Validators/
    JsonSchemaValidator.cs
```

## Tool abstraction

- `ITool` exposes a `ToolDefinition` (name, description, JSON schema for arguments) and `ExecuteAsync(ToolCall, CancellationToken)`.
- `ToolCall` carries `Id`, `Name`, and JSON `Arguments`.
- `ToolResult` carries `CallId`, `Status`, and `Content`.
- `ToolStatus` is `Succeeded`, `Failed`, or `Denied`.

## Registry and execution

- `ToolRegistry` stores tools by name and rejects duplicates. It lists definitions so they can be sent to a model.
- `ToolExecutor` runs one call through this pipeline:
  1. Find the tool. An unknown name returns `Failed`; since M14 the answer names the tools that exist.
  2. Validate the arguments against the tool schema with `IJsonSchemaValidator`. Invalid arguments return `Failed` with the validation errors.
  3. Execute the tool.
  4. Map `PolicyViolationException` to `Denied`, and any other exception to `Failed`. Cancellation is not swallowed.
- `JsonSchemaValidator` supports the schema subset used by the tools: `type`, `properties`, `required`, `enum`, `items`, and `additionalProperties`.

## Execution restrictions

- `IPathPolicy` / `WorkspacePathPolicy`: resolves a path inside the workspace root and throws `PolicyViolationException` for paths that escape it (for example `..` segments or absolute paths elsewhere).
- `ICommandPolicy` / `CommandAllowListPolicy`: allows only executables on an allow list and rejects shell operators (`; & | < > `` ` `` `$` and line breaks`).
- `IApprovalService`: asked before any state-changing action. A rejection returns `Denied`.
- `ICommandRunner` / `ProcessCommandRunner`: starts the process without a shell, passes arguments through `ArgumentList`, and kills the process tree on cancellation.

The check of a path is textual in M2. Since M12 the links of a path are resolved as well, and since D2 the name of a stream of Windows is refused: see [Workspace confinement](m12_production_readiness.md#workspace-confinement).

## Built-in tools

| Tool | Name | Approval | Notes |
|------|------|----------|-------|
| `ReadFileTool` | `read_file` | No | Reads a text file inside the workspace. Since M14 a directory and a missing file are answered with what the path is, named as the model named it |
| `WriteFileTool` | `write_file` | Yes | Creates parent directories as needed. Since D2 a file that exists keeps its byte order mark and its line endings, and writing the text that it has already needs no approval and writes nothing |
| `ListDirectoryTool` | `list_directory` | No | Lists entries of a directory. Since M14 a file and a missing directory are answered with what the path is, named as the model named it |
| `SearchFilesTool` | `search_files` | No | Searches a directory or, since M14, one file. Skips binary files, files over 1 MB and, since M14, the directories below the search that tools write: `.git`, `.vs`, `.idea`, `bin`, `obj` and `node_modules`; returns at most 100 matches and then `(results truncated)`. Since M14 a hit names its file by its path in the workspace, wherever the search started, and since D2 by its own place when the search started at a link |
| `RunCommandTool` | `run_command` | Yes | Checked by `ICommandPolicy`, run by `ICommandRunner` |
| `GitTool` | `git` | `add`, `commit` only | Operations `status`, `diff`, `log` (`--oneline -n 20`), `add`, `commit`; paths go through `IPathPolicy` |

`ToolJson` is an internal helper that builds schemas and reads typed arguments, which avoids repeated parsing code across tools.

## Deferred

- A user interface for `IApprovalService` (planned with the desktop application).
- Registering tools with a model request and running the loop (M3).
