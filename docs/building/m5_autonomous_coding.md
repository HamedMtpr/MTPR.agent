# M5 — Autonomous Coding: Building

- [Back to index](index.md)

## Prerequisites

- .NET SDK 10.0

## Restore, build and test

```bash
dotnet restore MTPR.Agent.slnx
dotnet build MTPR.Agent.slnx --no-restore --configuration Release
dotnet test MTPR.Agent.slnx --no-build --configuration Release
```

## Changes in this milestone

- Autonomous coding code is added to `MTPR.Agent.Core`. No new packages.
