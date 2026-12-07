# Unreleased

- [Back to index](index.md)

## M8 — Extension System

### Added

- Extension system: an extension is a folder with an `extension.json` manifest and assemblies. It is built outside the solution, installed by copying, and adds tools and context to the agent without a change to the core.
- Extension API: `IAgentExtension` with a start step that returns `ExtensionContributions` and a stop step, `IContextProvider` for context sections, `IWorkspaceChangingTool` for tools that change workspace files, and `ExtensionContext` with the manifest, the folder, the settings and the services of the built-in tools.
- Discovery by manifest: identifier, name, semantic version, API version, entry assembly, entry type and an optional schema of the settings. Unknown and repeated properties, identifiers that are used twice and other API versions are rejected.
- Extension manager (`ExtensionManager`, composed by `ExtensionManagerFactory`): starts every enabled and valid extension, reports the state of each one (active, disabled, failed or deactivated), and stops them in reverse order.
- Configuration per extension: an enabled flag and settings, read by `ExtensionConfigurationParser` and validated against the schema of the manifest before code is loaded.
- Isolation: a load context per extension with its own libraries, the API assembly shared from the host, assemblies loaded from memory so that files are never locked, a time limit on every call into an extension, and failures that are recorded for one extension only. Extensions are never loaded from the workspace.
- Extension tools in the namespace of their extension (`<extension id>__<tool name>`), validated and frozen at the start, and registered after the built-in tools.
- Extension context: sections that are collected for every run, attributed to their extension, limited in size and appended to the instructions.
- Execution log events for extensions: activated, deactivated, disabled, failed, warning and context provided.
- Tests at three levels, including extensions that are compiled and installed during the test, and an end-to-end test that builds an extension with the real SDK outside the solution and runs the coding agent as assembled in production.

### Changed

- `AgentRunnerFactory.CreateForCoding`, `AgentToolRegistryFactory.Create` and `AgentToolRegistryFactory.CreateForCoding` accept the active extensions. In a coding task, an extension tool that changes the workspace discards the build, test and review results.
- `AgentRunner` accepts a context builder and appends its context to the instructions of every run. The start of a run is logged before the instructions are built.
- `ToolExecutor` reports a tool whose arguments schema cannot be evaluated as a failed call instead of throwing.
- `ChangeTrackingTool` can ignore the `path` argument of a call and find the changes in the workspace content.

### Known limitations

- Extensions run in the process of the agent with its permissions. Isolation protects against faults, not against hostile code.
- A call that exceeds its time limit is abandoned, not stopped.
- Dependencies are found next to the entry assembly only. Native libraries, satellite resources and assets for a runtime identifier outside that folder are not loaded.
- Extensions are started once per manager. There is no reload of a single extension and no dependency between extensions.
- There is no separate package for the extension API.
- Behavior with a real model provider is not validated.

### Documentation

- [Implementation details](../coding/m8_extension_system.md)
- [Build guide](../building/m8_extension_system.md)
- [Testing](../testing/m8_extension_system.md)

## M7 — Code Review

### Added

- Review phase before completion: the `review_code` tool reviews the changes of a task and reports findings, a summary by severity and the reasons for an incomplete review.
- Change input read from Git: commits since the task baseline, staged changes, unstaged changes and untracked files, captured twice to detect concurrent changes.
- Deterministic checks for change size, code quality, test coverage, architecture, regression risk and test effectiveness.
- Coverage evidence bound to the test run: `run_tests` collects coverage into a directory of its own, and the review requires that the run executed every changed production file.
- Changed C# files without executable code need no coverage entry; this is decided from their syntax.
- Independent substantive review by a separate model invocation that receives only the task requirements, the changes and the verification evidence.
- Secondary analysis that attaches the supporting evidence and a confidence level to each finding.
- Coverage workflow in CI that fails below 100% line or branch coverage and uploads the test results and the coverage report.
- End-to-end tests with a real Git repository, build, test runner and coverage collector, including the whole agent loop assembled as in production.

### Changed

- `complete_task` and the final answer also require a complete review without errors of the current workspace state. A change or a test run discards an earlier review.
- The coding workflow instructions include the review as a step between the tests and completion.
- The cross-platform CI workflow also runs for `temp/**` branches.

### Known limitations

- The independent reviewer may be the same model as the author, and behavior with a real model provider is not validated.
- The deterministic checks rely on naming conventions and on the changes that the agent tools recorded.
- Coverage is checked per changed file, not per changed line.
- Binary changes cannot be reviewed, and a file in another language than C# always needs a coverage entry.
- Projects must support the cross-platform coverage collector.

### Documentation

- [Implementation details](../coding/m7_code_review.md)
- [Build guide](../building/m7_code_review.md)
- [Testing](../testing/m7_code_review.md)

## M6 — Git Integration

### Added

- Read-only git operations: `branch` (shows current branch) and `summary` (shows staged, unstaged, and untracked files via `git status --short`).
- `GitTool.ReadOnlyOperations`: centralized list of read-only operations used by `ChangeTrackingTool` to preserve build and test verification state.
- `CommitMessageValidator`: validates commit messages against `type(scope): summary` format before approval and execution.
- `commit --all` flag: when true, runs `git commit -a -m <message>` to stage all tracked changes; never stages untracked files.
- Dynamic approval messages for commit operations: shows file count and whether staged-only or staged+unstaged tracked files will be committed.
- `CommitMessageGenerator`: analyzes `git diff --stat` output to generate conventional commit messages with type, scope, and summary inference.
- Scope sanitization: converts scope to lowercase, replaces spaces and underscores with hyphens, removes invalid characters.
- `GenerateCommitMessageTool` (`generate_commit_message`): exposes commit message generation to the agent.
- Integration tests with real git operations in temporary repositories (`GitToolIntegrationTests`).
- Unit tests for all of the above; Core coverage remains at 100% of lines and branches.

### Changed

- `summary` operation changed from `git diff --stat` to `git status --short` to include untracked files.
- Commit message validation runs before approval and git execution, rejecting invalid messages immediately.

### Documentation

- [Implementation details](../coding/m6_git_integration.md)
- [Build guide](../building/m6_git_integration.md)
- [Testing](../testing/m6_git_integration.md)

## M5 — Autonomous Coding

### Added

- Coding session with plan tracking, build and test tools, diagnostic parsers, change tracking, and completion criteria.
- Tools `update_plan`, `build_project`, `run_tests`, and `complete_task`.
- Change tracking for mutating tools, including workspace content snapshots around `run_command` and `git`, which invalidate earlier build and test results.
- `VerifiedChangesCompletionCriteria` and `MsBuildCompiledSourceEvaluator`, which require a build and a passing test run on the same target after the last change, and check that changed source files are covered by that target.
- Completion enforcement in `AgentRunner`: a final answer is rejected while completion criteria are unmet.
- `AgentRunnerFactory.CreateForCoding`, `AgentToolRegistryFactory.CreateForCoding`, and `CodingSystemPromptBuilder`.
- Unit tests for all of the above and three `RealDotnet` integration tests (build repair, test repair, and production-code repair against an unchanged acceptance test); Core coverage reaches 100% of lines and branches.

### Changed

- `AgentRunner` now requires completion criteria and a coding session when created for coding.
- `ProcessCommandRunner` disables MSBuild node reuse and the shared compilation server, and stops a command after five minutes with exit code `-1`.
- `ProjectInfo` and `ProjectParser` provide the project data needed by the coding workflow.

### Known limitations

- Live-model end-to-end verification of autonomous coding is deferred until the desktop application is complete.
- Solution targets with changed source files are rejected because active project configurations are not resolved yet.
- Project references are followed only when both projects have the same single target framework; complex reference graphs and multi-targeted references keep completion unmet.
- Evaluated compile items may differ from compiler inputs modified by build targets, and passing tests cannot prove all task requirements.

### Documentation

- [Implementation details](../coding/m5_autonomous_coding.md)
- [Build guide](../building/m5_autonomous_coding.md)
- [Testing](../testing/m5_autonomous_coding.md)

## M4 — Repository Intelligence

### Added

- Repository scanning, solution and project detection, dependency discovery, source-tree summaries, and test-project detection.
- Git analysis and initial Roslyn-based C# type summaries, combined into a structured `RepositoryInfo`.
- `analyze_repository` tool and `AgentToolRegistryFactory`, making repository analysis available to the agent within its workspace.
- Configurable C# analysis limit through `RepositoryAnalysisOptions` (500 files by default).
- Repository analysis and tool integration tests; Core coverage reaches 100% of lines and branches with generated code excluded.
- `Microsoft.CodeAnalysis.CSharp` 5.0.0 for syntax analysis.

### Changed

- `coverlet.runsettings` also excludes code marked with `GeneratedCodeAttribute` or `CompilerGeneratedAttribute`.

### Documentation

- [Implementation details](../coding/m4_repository_intelligence.md)
- [Build guide](../building/m4_repository_intelligence.md)
- [Testing](../testing/m4_repository_intelligence.md)

## M3 — Agent Execution Loop

### Added

- Agent loop: `AgentRunner` implements `IAgentRunner` and runs the task through reason, tool selection, tool execution, observation, and repeat until completion.
- Text-based tool-call protocol: `SystemPromptBuilder`, `ToolCallParser`, `ToolCallParseResult`, and `ToolResultFormatter`.
- Execution state and events: `AgentExecutionState`, `AgentEvent`, and `AgentEventKind`.
- Iteration limits and failure handling through `AgentOptions` (`MaxIterations`, `MaxConsecutiveFailures`), with `AgentStatus.IterationLimitReached`.
- Cancellation support through `CancellationToken`.
- Execution logging through `IAgentLogger` and `NullAgentLogger`.
- Agent models and abstractions grouped under `Models/Agents` and `Abstractions/Agents`.
- Unit tests for all of the above, with branch coverage at 100% for `MTPR.Agent.Core` source (generated code excluded).
- Integration test `AgentRunnerIntegrationTests`: a multi-step task with real file tools in a temporary workspace.
- `coverlet.runsettings`: excludes generated code under `obj/` from the coverage report.

### Changed

- `AgentResult` includes `Iterations` (defaults to `0`).
- Private `const` fields across the solution use camelCase without an underscore.
- CI test step and the M2 testing guide use `coverlet.runsettings` for coverage.

### Documentation

- [Implementation details](../coding/m3_agent_execution_loop.md)
- [Build guide](../building/m3_agent_execution_loop.md)
- [Testing](../testing/m3_agent_execution_loop.md)

## M2 — Tool System

### Added

- Tool abstraction: `ITool`, `ToolDefinition`, `ToolCall`, `ToolResult`, and `ToolStatus`.
- `ToolRegistry` and `ToolExecutor` with JSON schema argument validation.
- Execution restrictions: `WorkspacePathPolicy`, `CommandAllowListPolicy`, `IApprovalService`, and `ProcessCommandRunner` (no shell).
- Tools: `read_file`, `write_file`, `list_directory`, `search_files`, `run_command`, and `git` (status, diff, log, add, commit).
- Unit tests for all of the above, with line and branch coverage at 100% for `MTPR.Agent.Core`.

### Documentation

- [Implementation details](../coding/m2_tool_system.md)
- [Build guide](../building/m2_tool_system.md)
- [Testing](../testing/m2_tool_system.md)

## M1 — LLM Integration

### Added

- Provider-independent LLM abstraction in `MTPR.Agent.Core`: `ILanguageModel`, `LanguageModelRequest`, `LanguageModelResponse`, `LanguageModelChunk`, `Conversation`, `ChatMessage`, `TokenUsage`, `FinishReason`, and `LanguageModelException`.
- Conversation context with optional system instructions.
- Completion and streaming (`CompleteAsync`, `StreamAsync`) for all providers.
- Shared OpenAI chat completions implementation (`OpenAiProtocol`).
- Providers: GapGPT, OpenAI, OpenAI-compatible (including local models such as Ollama, LM Studio, and llama.cpp), Anthropic, and Google Gemini.
- Unit tests for Core and every provider, with branch and statement coverage at 100% for the merged Core, GapGpt, and OpenAiCompatible projects.

### Changed

- `coverlet.collector` is referenced once in `Mtpr.TestUtilities`.

### Documentation

- [Implementation details](../coding/m1_llm_integration.md)
- [Build guide](../building/m1_llm_integration.md)
- [Testing](../testing/m1_llm_integration.md)

## M0 — Project Foundation

### Added

- .NET 10 solution (`MTPR.Agent.slnx`) with shared `Directory.Build.props`, `Directory.Packages.props`, and `.editorconfig`.
- `MTPR.Agent.Core` with the initial abstractions: `IAgentTask`, `IAgentRunner`, `AgentTask`, `AgentResult`, and `AgentStatus`.
- Test infrastructure: `MTPR.Agent.Core.Tests` (xUnit v3, AwesomeAssertions, NSubstitute) and the shared `Mtpr.TestUtilities` base classes `UnitTest` and `IntegrationTest`.
- Continuous integration workflow that builds and tests on Ubuntu, Windows, and macOS.
- Apache License 2.0 (`LICENSE`, `NOTICE`).
- Initial documentation structure, README, roadmap, and commit guide.

### Documentation

- [Implementation details](../coding/m0_project_foundation.md)
- [Build guide](../building/m0_project_foundation.md)
- [Testing](../testing/m0_project_foundation.md)
