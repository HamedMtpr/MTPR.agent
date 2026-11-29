# M2 — Tool System: Testing

- [Back to index](index.md)

## Running tests

```bash
dotnet test MTPR.Agent.slnx --configuration Release
```

## Coverage

```bash
dotnet test MTPR.Agent.slnx --configuration Release --settings coverlet.runsettings --collect:"XPlat Code Coverage"
```

## Test suite

All tests are in `MTPR.Agent.Core.Tests`.

| Area | Scope |
|------|-------|
| Models | `ToolCall`, `ToolResult`, `ToolDefinition`, and the M1 request and response models |
| Registries | Registration, duplicate names, lookup, listing |
| Validators | Types, required properties, enums, array items, additional properties |
| Executors | Unknown tool, invalid arguments, success, tool exception, policy violation mapped to `Denied`, cancellation |
| Policies | Workspace escape attempts, absolute paths, allow list, shell operators |
| Runners | Real process execution, exit code, output capture, cancellation |
| Tools | Each tool: success, invalid input, policy denial, approval granted and rejected |

## Test doubles

Test doubles are in `TestDoubles`: `StubTool`, `ThrowingTool`, `StubApprovalService` (counts requests), and `StubCommandRunner`. `WorkspaceTestBase` gives file tool tests a temporary workspace that is deleted afterwards.

`GitToolTests` use `StubCommandRunner`, so they do not need a real repository. `ProcessCommandRunnerTests` run the real `dotnet` executable.

## Coverage status

`MTPR.Agent.Core` reports 100% line coverage and 100% branch coverage.
