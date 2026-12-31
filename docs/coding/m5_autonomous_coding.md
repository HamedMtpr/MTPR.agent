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
- `ChangeTrackingTool` decorates `write_file`, `run_command` and `git`. Calls that may change files and were not denied reset the build and test verification state; read-only Git status, diff and log calls do not.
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


## Change coverage by the verified target

`CodingSession` records changed paths. Source changes require an evaluator and are checked against evaluated compile items; the three-argument constructor cannot verify them. For other build-related files, ownership is inferred from projects in the nearest ancestor folder containing project files. Other non-code files do not require build coverage. A change is also unmet when its location is unknown, including for solution targets. Read-only Git operations do not record a change. For `run_command` and other Git operations, workspace file contents are hashed before and after the call, and created, modified and deleted paths are recorded. Git metadata is excluded. If a snapshot cannot be taken, including when a symbolic link is encountered, the location remains unknown and requires manual verification. These operations still invalidate earlier verification when no file changed.

Since D2 the criteria compare paths by the place that they name, for the target of the build and that of the tests, and for the changed paths and the evaluated compile items; see [Which paths are one](m11_autonomous_software_engineering.md#which-paths-are-one). Before, a build of `./App.csproj` and a test run of `App.csproj` were two targets, and completion asked for another build or test run of the same project. In the coverage of the changes, a project was taken for another one whose path differs only in case, also where the file system keeps two. A changed path is named once in the message, whatever the calls wrote.

The coding runner factory configures `MsBuildCompiledSourceEvaluator` for `.cs`, `.fs` and `.vb` changes. For a project target, it requests approval to query MSBuild's evaluated `Compile` items and checks each target framework separately. It also follows enabled project references when the referencing and referenced projects each have the same single target framework and no custom reference-build metadata. Cycles, different or ambiguous frameworks, custom reference-build metadata and failed evaluations prevent completion. It compares workspace snapshots around the query and invalidates build and test results if evaluation changes files. If evaluation fails or is denied, completion remains unmet. Solution targets with changed source files are currently rejected because the solution's active project configurations are not yet resolved; build and test an explicit project target instead. Evaluated items do not include changes made later by build targets, so evaluation is not proof of actual compiler inputs or task correctness.

When a build runs without an explicit target, `dotnet` picks the single solution or project file in the workspace root. The criteria resolve the same default: exactly one such file becomes the effective target and is checked like an explicit one; zero or several make the criterion unmet and ask for an explicit target.

## Hang prevention

`ProcessCommandRunner` protects the agent from commands that never return:

- Every command runs with the environment variables `MSBUILDDISABLENODEREUSE=1` and `UseSharedCompilation=false`. MSBuild worker nodes and the shared compiler server then exit with the build instead of keeping the output pipes open.
- Every command has a timeout of five minutes by default (`ProcessCommandRunner.DefaultTimeout`). The constructor accepts another value. When the timeout is exceeded, the process tree is killed and the runner returns exit code `-1` with a message that names the timeout, so the build or test tool reports a failure the model can react to. Cancellation by the caller still throws `OperationCanceledException`.
