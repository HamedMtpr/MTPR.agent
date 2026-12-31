# M6 — Git Integration: Coding

- [Back to index](index.md)

## Scope

- `GitTool` (`git`) runs read-only operations `status`, `diff`, `log`, `branch` and `summary`, and the changing operations `add` and `commit`.
- `branch` runs `git branch --show-current`, so the agent knows the active branch.
- `summary` runs `git status --short`, which shows staged, unstaged, and untracked files with their status codes.
- `GitTool.ReadOnlyOperations` is the single list of read-only operations. `ChangeTrackingTool` uses it, so these operations do not reset build and test verification.
- `add` and `commit` require user approval before execution.
- `CommitMessageValidator` checks the first line of a commit message against `type(scope): summary` from the commit guide. `GitTool` rejects an invalid message with a failed result before asking for approval or running git.
- `commit` accepts an optional `all` flag, off by default. When true it runs `git commit -a -m <message>`, which stages all tracked changes and commits in one step. It never stages untracked files.
- Approval policy: commit operations show the message and Git's status entries for the staged files, or for staged and unstaged tracked files when `all` is true. A failed status preview blocks the commit. The message format check applies to both modes.

## Commit message generation

- `CommitMessageGenerator` analyzes `git diff --stat` output to generate conventional commit messages.
- It infers the type (feat, fix, test, docs, refactor, chore, perf, style) based on file paths and change patterns.
- It infers the scope from the directory or file name, sanitizing invalid characters (spaces, underscores, special characters) to produce valid scope names.
- It suggests a summary from diff statistics; insertions or deletions alone do not prove that a file was added or removed, so the suggestion needs review.
- `GenerateCommitMessageTool` (`generate_commit_message`) exposes this capability to the agent. The tool is registered in `AgentToolRegistryFactory` and available in all agent sessions.
- The generator produces messages that follow `CommitMessageValidator.ExpectedFormat`.

## Implementation notes

- The generator checks staged changes first (`git diff --cached --stat`), then falls back to unstaged changes. Git failures are reported as errors; untracked files are not included in the suggestion.
- Type inference: test files → test, doc files → docs, more deletions than insertions → refactor, tool files → feat.
- Scope inference: single file → parent directory or file name, multiple files → common prefix directory. Scope names are sanitized by converting to lowercase, replacing spaces and underscores with hyphens, and removing all characters except alphanumeric and hyphens.
- Summary inference: single file → add/update/remove + file name, multiple files → update N files or refactor/add based on changes. The textual `--stat` parser is heuristic and depends on Git's output format; binary changes, renamed paths and localized summaries may produce generic or misleading suggestions.
- Commit approval uses `git status --porcelain=v1 --untracked-files=no`. A file with both staged and unstaged changes appears once. The preview is a snapshot: changes made by another process after the preview are not locked, and Git hooks may also affect commit behavior.
- Paths go to Git relative to the workspace and with `/`. Git compares names letter by letter, also on a drive that finds one file in every case of its name. A path in another case found nothing there, and Git did not say so: `diff` was empty and `add` staged nothing. Since D2 `GitTool` asks the file system how it keeps the name, see [Which paths are one](m11_autonomous_software_engineering.md#which-paths-are-one), and passes a path that is written in another case as the pattern `:(icase)SRC/app.cs`. This holds for `status`, `diff`, `log`, `show` and `add`. `blame` takes a path and no pattern, and it fails with the name that it does not know.
- A name that Git shows is passed on as it stands. When a file was renamed only in case, Git goes on with the old name on such a drive, and the file is found by that name. The name that the directory keeps finds nothing then, because it is written as the file system has it.
