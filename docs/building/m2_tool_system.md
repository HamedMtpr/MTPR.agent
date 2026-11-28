# M2 — Tool System: Building

- [Back to index](index.md)

## Prerequisites

- .NET SDK 10.0 (`dotnet --version` should report `10.0.x`)
- Git, available on `PATH` (used by `GitTool` tests)

## Restore, build and test

From the repository root:

```bash
dotnet restore MTPR.Agent.slnx
dotnet build MTPR.Agent.slnx --no-restore --configuration Release
dotnet test MTPR.Agent.slnx --no-build --configuration Release
```

## Changes in this milestone

- All code is added to `MTPR.Agent.Core` and `MTPR.Agent.Core.Tests`.
- No new projects and no new NuGet packages.
- `ProcessCommandRunnerTests` start the `dotnet` executable, so it must be on `PATH`.
