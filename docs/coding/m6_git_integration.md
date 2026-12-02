# M6 — Git Integration: Coding

- [Back to index](index.md)

## Scope

- `GitTool` (`git`) runs read-only operations `status`, `diff`, `log`, `branch` and `summary`, and the changing operations `add` and `commit`.
- `branch` runs `git branch --show-current`, so the agent knows the active branch.
- `summary` runs `git diff --stat`, which gives a per-file change summary.
- `GitTool.ReadOnlyOperations` is the single list of read-only operations. `ChangeTrackingTool` uses it, so these operations do not reset build and test verification.
- `add` and `commit` still require user approval.
- `CommitMessageValidator` checks the first line of a commit message against `type(scope): summary` from the commit guide. `GitTool` rejects an invalid message with a failed result before asking for approval or running git.
- `commit` accepts an optional `all` flag, off by default. When true it runs `git commit -a -m <message>`, which stages all tracked changes and commits in one step. It never stages untracked files.
- Approval policy: the automatic commit uses the same approval as a normal commit, so the agent never commits without the user. The approval text states that all tracked changes will be staged. The message format check applies to both modes.

## Commit message generation

- `CommitMessageGenerator` analyzes `git diff --stat` output to generate conventional commit messages.
- It infers the type (feat, fix, test, docs, refactor, chore, perf, style) based on file paths and change patterns.
- It infers the scope from the directory or file name.
- It infers the summary from the nature of changes (add, update, remove, refactor).
- `GenerateCommitMessageTool` (`generate_commit_message`) exposes this capability to the agent.
- The generator produces messages that follow `CommitMessageValidator.ExpectedFormat`.

## Implementation notes

- The generator checks staged changes first (`git diff --cached --stat`), then falls back to unstaged changes.
- Type inference: test files → test, doc files → docs, more deletions than insertions → refactor, tool files → feat.
- Scope inference: single file → parent directory or file name, multiple files → common prefix directory.
- Summary inference: single file → add/update/remove + file name, multiple files → update N files or refactor/add based on changes.
