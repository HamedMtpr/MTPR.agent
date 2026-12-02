# M6 — Git Integration: Testing

- [Back to index](index.md)

## Scope

- `GitToolTests` covers `branch` (`branch --show-current`) and `summary` (`status --short`). Both run without approval.
- `ChangeTrackingToolTests` covers that `branch` and `summary` keep build and test results, like `status`, `diff` and `log`.
- `CommitMessageValidatorTests` covers valid and invalid commit subjects (type, scope, spacing, empty and multi-line messages).
- `GitToolTests` covers that an invalid commit message fails before approval and without running git.
- `GitToolTests` covers `commit` with `all` set to true (adds `-a`) and to false (no `-a`).
- `GitToolIntegrationTests` covers real git operations in a temporary repository: commit with staged vs all tracked files, summary output, approval messages with file entries, and message generation through the registered tool. Git must be on `PATH`.
- `CommitMessageGeneratorTests` covers various diff patterns: staged vs unstaged changes, test files, doc files, refactorings, single and multiple files, scope sanitization (spaces, underscores, special characters).
- `GenerateCommitMessageToolTests` covers the tool's integration with the generator.
- `AgentToolRegistryFactoryTests` covers registration of `generate_commit_message` and propagation of Git failures through the tool executor. A failed commit preview is also tested before approval.

## Run

```bash
dotnet test MTPR.Agent.slnx --configuration Release
```
