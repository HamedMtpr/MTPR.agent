# M6 — Git Integration: Testing

- [Back to index](index.md)

## Scope

- `GitToolTests` covers `branch` (`branch --show-current`) and `summary` (`diff --stat`). Both run without approval.
- `ChangeTrackingToolTests` covers that `branch` and `summary` keep build and test results, like `status`, `diff` and `log`.

- `CommitMessageValidatorTests` covers valid and invalid commit subjects (type, scope, spacing, empty and multi-line messages).
- `GitToolTests` also covers that an invalid commit message fails before approval and without running git.
- `GitToolTests` covers `commit` with `all` set to true (adds `-a`) and to false (no `-a`).
- `CommitMessageGeneratorTests` covers various diff patterns: staged vs unstaged changes, test files, doc files, refactorings, single and multiple files.
- `GenerateCommitMessageToolTests` covers the tool's integration with the generator.

## Run

```bash
dotnet test MTPR.Agent.slnx --configuration Release
```
