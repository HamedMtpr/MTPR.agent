# M5 — Autonomous Coding: Testing

- [Back to index](index.md)

## Scope

- `BuildDiagnosticParserTests` and `TestFailureParserTests` cover compiler and test output parsing.
- `CodingSessionTests` covers the plan and the build and test verification states, including the reset after a change. It also checks what several changes did together: a file that got its old content back is the file of an earlier test run, and a content that is not known counts as another one.
- `VerifiedChangesCompletionCriteriaTests` covers the rule that build and tests must pass after the last change on one target. It checks that two ways to write a path are one target and one changed file, and that two projects whose paths differ only in case are two where the file system keeps both. What is written around the evaluation of a project discards the results and is not recorded as a change of the task.
- `AgentRunnerFactoryTests` checks that a coding runner rejects a final answer while changes are unverified.
- `AgentToolRegistryFactoryTests` checks that every tool that changes files is wrapped by `ChangeTrackingTool`, and that read-only tools are not. A move and an upgrade of a package that changed no file keep the results, and a command and a Git operation discard them.
- `ChangeTrackingToolTests` covers what counts as a change. The content of the file that a call names decides, and not the result of the call: a call that succeeds and leaves the content as it was records nothing and keeps the results, and a call that fails or throws after it wrote a part of its change is a change.
  A change that keeps the length of the file, one of its line endings or of its byte order mark, and one in a file of any size are found, and a content that cannot be read counts as changed.
  A call that names no file, or a directory, is judged by the files of the whole workspace. A command discards the results also when it changed no file, and a denied call keeps them.
- `ChangeTrackingOfFileToolsTests` checks the same with the real file tools: a write, an edit, a move and a deletion are changes when they leave another content behind. A call that leaves the content as it was, and one that names a directory, are none.
  What the user changed in the file while the call waited for the approval is found as well.
- `DotnetCommandToolsTests` covers `BuildProjectTool` and `RunTestsTool`: arguments, target resolution, approval
  denial, state recording, diagnosis and the limit on listed items. Targets other than a solution or project (for example `evil.sh`) are rejected with no runner call, and a zero exit code with no counted tests is `Failed`.
  The command and the session get the same project, however the target is written, and a target with backslashes that leads out of the workspace is refused on every system.
- `UpdatePlanToolTests` and `CompleteTaskToolTests` cover plan storage and the completion check.
- `AgentRunnerTests` covers the completion enforcement: a premature final answer is rejected with a warning until the
  completion criteria are met, the run ends with `IterationLimitReached` if they are never met, and the runner requires both the criteria and the session.
- `CodingSystemPromptBuilderTests` covers the workflow prompt, and `AgentToolRegistryFactoryTests` covers
  `CreateForCoding`.
- Tests use `StubTool` and `FailingTool` from `TestDoubles`. Command execution is covered by the existing
  `StubCommandRunner` and `SequenceCommandRunner`.

## Run

```bash
dotnet test MTPR.Agent.slnx --configuration Release
```

## Coverage

```bash
dotnet test MTPR.Agent.slnx --configuration Release --settings coverlet.runsettings --collect:"XPlat Code Coverage"
```

## Result

The latest full solution run passed 373 tests, including the three `RealDotnet` repair and acceptance workflows and the project-reference evaluation test. Each production assembly had 100% line and branch coverage in at least one of the seven coverage reports, using `coverlet.runsettings`. These figures describe the code exercised by the automated tests; they do not establish the scope of files compiled by an arbitrary MSBuild project.

Each test project's own report lists the other assemblies as uncovered. That is expected, so evaluate coverage per assembly against the report of the project that tests it.

## Deferred: live-model end-to-end verification

All automated tests use a stubbed language model.
They prove that the loop, tools, completion criteria, and repair cycle behave correctly when the model emits valid tool calls.
They do not prove that a real model follows the coding workflow prompt and completes a task on its own.

The live-model verification is deferred until the desktop application is complete.
It requires an API key, network access, and non-deterministic model output, so it is not part of the automated suite and is not a merge gate for M5.

When it is performed, it should:

- Use a small sample project outside the main solution with a failing test, so that a build or test failure and a repair are required.
- Run one task with one provider and record the full event log.
- Record the date, provider, model, iteration count, and number of repairs in this document.
- Feed any prompt or formatting problem found back into `CodingSystemPromptBuilder` or `ToolResultFormatter`.

Risk accepted until then: prompt and tool-call quality with real models is unverified.

## Real dotnet integration test

`RunAsync_Should_RepairProductionCode_When_IndependentAcceptanceTestFails` creates a test project with a broken production method and an independent acceptance test. A scripted model receives the real failing test result, changes only the production file, and builds and tests the explicit project target again. The test asserts success and verifies the acceptance test remains unchanged.

`RunAsync_Should_RepairFailedTest_When_RealDotnetCommandsRun` exercises the complementary path: a real failing test is reported to the scripted model, which repairs it, rebuilds and reruns the test successfully.

`AgentRunnerIntegrationTests.RunAsync_Should_RepairBuildError_When_RealDotnetCommandsRun` runs the coding workflow with a stub language model and the real `ProcessCommandRunner`. It writes a sample xunit project with a compilation error, builds it, repairs the file, builds again and runs the tests with real `dotnet build` and `dotnet test` commands. It requires the dotnet SDK and the sample project's NuGet packages in the local global package cache; restore the solution first. The sample uses only that cache as a package source, and the workflow is cancelled when it exceeds the time limit that the tests with the real SDK share. The stub language model records every request, so the test asserts `RequestCount == 7`: writing the project file, writing the broken source, the failing build, the repair, the second build, the test run and the final answer. It also asserts that the conversation sent after the failed build contains the compiler diagnostic (`CS1002`) and the file name `CalculatorTests.cs`, which proves that the model received the build error it needs to repair the code. The test has the `RealDotnet` trait, so it can be filtered:

- Run only: `dotnet test --filter "Category=RealDotnet"`
- Exclude: `dotnet test --filter "Category!=RealDotnet"`

## Hang prevention tests

`ProcessCommandRunnerTests` covers the timeout (a zero timeout returns exit code `-1` and a message that names the timeout) and the environment variables (an MSBuild probe project reads `MSBUILDDISABLENODEREUSE` and `UseSharedCompilation` from the child process). Both tests need the dotnet SDK on `PATH`.
