# M4 — Repository Intelligence: Building

- [Back to index](index.md)

## Prerequisites

- .NET SDK 10.0 (`dotnet --version` should report `10.0.x`)
- Git on `PATH` (used by `GitAnalyzer`; the analysis still works without it and reports no git information)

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

- Repository analysis code is added to `MTPR.Agent.Core` and its tests to `MTPR.Agent.Core.Tests`.
- New NuGet package: `Microsoft.CodeAnalysis.CSharp` 5.0.0 (central package version in `Directory.Packages.props`).
