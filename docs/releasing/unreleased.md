# Unreleased

- [Back to index](index.md)

## M5 — Autonomous Coding

### Added

- Coding session with plan tracking, build and test tools, diagnostic parsers, change tracking, and completion criteria.
- Completion enforcement in `AgentRunner`: a final answer is rejected while completion criteria are unmet.
- `AgentRunnerFactory.CreateForCoding`, and `AgentRunner` now requires completion criteria and a coding session.
- `AgentToolRegistryFactory.CreateForCoding` and `CodingSystemPromptBuilder`.

### Known limitations

- Live-model end-to-end verification of autonomous coding is deferred until the desktop application is complete.
- Source membership for solution targets and complex project references is not supported. Evaluated compile items may differ from compiler inputs modified by build targets, and passing tests cannot prove all task requirements.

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
