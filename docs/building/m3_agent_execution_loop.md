# M3 — Agent Execution Loop: Building

- [Back to index](index.md)

## Prerequisites

- .NET SDK 10.0 (`dotnet --version` should report `10.0.x`)

## Restore, build and test

From the repository root:

```bash
dotnet restore MTPR.Agent.slnx
dotnet build MTPR.Agent.slnx --no-restore --configuration Release
dotnet test MTPR.Agent.slnx --no-build --configuration Release
```

Coverage report (generated code under `obj/` is excluded by `coverlet.runsettings`):

```bash
dotnet test MTPR.Agent.slnx --no-build --configuration Release --settings coverlet.runsettings --collect:"XPlat Code Coverage"
```

## Changes in this milestone

- All code is added to `MTPR.Agent.Core` and `MTPR.Agent.Core.Tests`.
- No new projects and no new NuGet packages.
- `coverlet.runsettings` is added at the repository root and used by the CI test step.
