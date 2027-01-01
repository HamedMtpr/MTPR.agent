# M5 — Autonomous Coding: Coding

- [Back to index](index.md)

## Workflow

Task → Inspect Repository → Plan → Implement → Build → Test → Diagnose → Repair → Validate.
`CodingSystemPromptBuilder` teaches the model this workflow.

## Components

- `CodingSession`: holds the plan (`PlanStep`) and the `VerificationState` of build and tests.
- `BuildDiagnosticParser` / `TestFailureParser`: turn dotnet output into `BuildDiagnostic` and `TestFailure` records for diagnosis.
- Tools: `update_plan`, `build_project`, `run_tests`, `complete_task`. `DotnetCommandTool` is the shared base of the build and test tools.
- Target validation: the optional `target` must be a `.sln`, `.slnx`, `.csproj`, `.fsproj` or `.vbproj` file. Any other path (for example `evil.sh`) fails before the approval prompt and nothing runs.
- The recorded target: since D2 `DotnetCommandTool` finds the project before the command runs. It passes the full path of this project to the command, and the session keeps its path relative to the workspace, however the call wrote it. A backslash in a target separates two names on every system, because MSBuild reads it so, and a target that leads out of the workspace this way is refused. See [Which paths are one](m11_autonomous_software_engineering.md#which-paths-are-one).
- `ChangeTrackingTool` decorates every tool that can change files: `write_file`, `edit_file`, `move_file`, `delete_file`, `update_package`, `run_command`, `git` and the tools of extensions that change the workspace. It finds out what a call changed, records it in the session and resets the build and test verification state. Since D2 the content of the files decides, and not the result of the call; see [What counts as a change](#what-counts-as-a-change).
- `VerifiedChangesCompletionCriteria` (`ICompletionCriteria`): the task completes only when build and tests have passed after the last change, on the same target.
- `AgentToolRegistryFactory.CreateForCoding` composes everything.

## Repair loop

Failed build or test results return parsed diagnostics; the model edits files and repeats until `complete_task` succeeds.

## Test outcome rules

- A test run succeeds only when the exit code is `0` and at least one test was counted from the `Total:` line.
- An exit code of `0` with no counted tests (for example, a run that found no tests) is `Failed`. The output is reported as "No tests were executed."
- A build succeeds only when the exit code is `0`.

## Completion enforcement

`AgentRunner` does not treat the model's final answer as success on its own.
When the runner receives `VerifiedChangesCompletionCriteria` and the shared `CodingSession`, every final answer is checked with `GetUnmetAsync`.
Unmet criteria produce a `Warning` event and a user message that lists them, and the loop continues.
If the criteria are never met, the run ends with `IterationLimitReached`.
`AgentRunner` requires both the criteria and the session, so completion is always enforced.
`AgentRunnerFactory.CreateForCoding` (`Factories/`) is the composition root for coding runs.
It creates one `CodingSession` and one `VerifiedChangesCompletionCriteria` and passes them to both the tool registry and the runner.

## What counts as a change

A call can succeed without changing anything: the model writes a file again with the content that it has, or replaces a text with itself. Since D2 such a call is no change of the task. `ChangeTrackingTool` compares what identifies the content of the files before and after the call. The result of the call is not asked, because a call that fails can have written a part of its change.

| The call | What the session records | Earlier build, test and review results |
|---|---|---|
| Names a file that has another content afterwards, or that was created or deleted | The path, with what identifies the content before and after | Discarded |
| Names a file that has the same content afterwards, also when the call succeeded | Nothing | Kept |
| Moves a file, upgrades a package, or names a directory | Every file that differs between the workspace before and after the call, without those that Git ignores | Discarded when a file differs, kept otherwise |
| Is a command, `git add`, `git commit` or a tool of an extension | The same | Always discarded, because such a call can change more than files |
| Leaves something behind that cannot be read or compared | A change with an unknown content, or at an unknown location | Discarded |
| Was denied by the user, or only reads from Git | Nothing | Kept |

What identifies a content is a hash of the whole file, whatever its size. So a change that keeps the length of the file is seen like any other one, and so is one of the line endings or of the byte order mark alone. A file that does not exist has an identity of its own. `write_file` and `edit_file` keep the line endings and the byte order mark of a file, so a model that writes line feeds into a file with Windows line endings makes no such change by accident.

The session keeps the changes in their order among the test runs, and tells from them what several calls did together. A file that was changed and then got its old content back is the file that it was before, so such a detour is neither the fix of a test nor an upgrade of a package; see [Reproduction](m11_autonomous_software_engineering.md#reproduction) and [Plan, package versions and pull request](m11_autonomous_software_engineering.md#plan-package-versions-and-pull-request). Its path stays one of the changed paths, which the build and the review have to cover.

## Change coverage by the verified target

`CodingSession` records changed paths. Source changes require an evaluator and are checked against evaluated compile items; the three-argument constructor cannot verify them. For other build-related files, ownership is inferred from projects in the nearest ancestor folder containing project files. Other non-code files do not require build coverage. A change is also unmet when its location is unknown, including for solution targets. Read-only Git operations do not record a change. For a call that names no file, such as a command or another Git operation, workspace file contents are hashed before and after the call, and created, modified and deleted paths are recorded. Git metadata is excluded. If a snapshot cannot be taken, including when a symbolic link is encountered, the location remains unknown and requires manual verification. Commands and Git operations still invalidate earlier verification when no file changed.

Since D2 the criteria compare paths by the place that they name, for the target of the build and that of the tests, and for the changed paths and the evaluated compile items; see [Which paths are one](m11_autonomous_software_engineering.md#which-paths-are-one). Before, a build of `./App.csproj` and a test run of `App.csproj` were two targets, and completion asked for another build or test run of the same project. In the coverage of the changes, a project was taken for another one whose path differs only in case, also where the file system keeps two. A changed path is named once in the message, whatever the calls wrote.

The coding runner factory configures `MsBuildCompiledSourceEvaluator` for `.cs`, `.fs` and `.vb` changes. For a project target, it requests approval to query MSBuild's evaluated `Compile` items and checks each target framework separately. It also follows enabled project references when the referencing and referenced projects each have the same single target framework and no custom reference-build metadata. Cycles, different or ambiguous frameworks, custom reference-build metadata and failed evaluations prevent completion. It compares workspace snapshots around the query and invalidates the build, test and review results if files changed in the meantime or the workspace cannot be compared. What changed there is the work of MSBuild or of another program, so since D2 it is not recorded as a change of the task; the next review reads it from Git like every other change. If evaluation fails or is denied, completion remains unmet. Solution targets with changed source files are currently rejected because the solution's active project configurations are not yet resolved; build and test an explicit project target instead. Evaluated items do not include changes made later by build targets, so evaluation is not proof of actual compiler inputs or task correctness.

When a build runs without an explicit target, `dotnet` picks the single solution or project file in the workspace root. The criteria resolve the same default: exactly one such file becomes the effective target and is checked like an explicit one; zero or several make the criterion unmet and ask for an explicit target.

## Hang prevention

`ProcessCommandRunner` protects the agent from commands that never return:

- Every command runs with the environment variables `MSBUILDDISABLENODEREUSE=1` and `UseSharedCompilation=false`. MSBuild worker nodes and the shared compiler server then exit with the build instead of keeping the output pipes open.
- Every command has a timeout of five minutes by default (`ProcessCommandRunner.DefaultTimeout`). The constructor accepts another value. When the timeout is exceeded, the process tree is killed and the runner returns exit code `-1` with a message that names the timeout, so the build or test tool reports a failure the model can react to. Cancellation by the caller still throws `OperationCanceledException`.
