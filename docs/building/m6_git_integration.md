# M6 — Git Integration: Building

- [Back to index](index.md)

## Prerequisites

- .NET SDK 10.0
- Git on `PATH`

## Restore, build and test

```bash
dotnet restore MTPR.Agent.slnx
dotnet build MTPR.Agent.slnx --no-restore --configuration Release
dotnet test MTPR.Agent.slnx --no-build --configuration Release
```

## Changes in this milestone

- `GitTool` gains the `branch` and `summary` operations.
- `CommitMessageValidator` and `CommitMessageGenerator` added for commit message validation and generation.
- `GenerateCommitMessageTool` registered in `AgentToolRegistryFactory`.
- Integration tests added with real git operations.
- No new packages.
