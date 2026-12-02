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

The agent (LLM model) writes commit messages. The tool description states the required format (`CommitMessageValidator.ExpectedFormat`), and `CommitMessageValidator` enforces it before the commit runs. This approach relies on the model's ability to generate appropriate commit messages from context.

## Not yet implemented

- Advanced commit message generation: a separate component that automatically derives commit messages from the diff output is not implemented. The current approach relies on the model to generate messages.
