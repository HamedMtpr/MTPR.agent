# MTPR Agent Roadmap

- [Back to index](index.md)

## Development Strategy

The project will be developed incrementally through milestones.

Each milestone should produce a usable capability rather than only internal infrastructure.

The roadmap is intentionally outcome-oriented and may evolve as the architecture and experiments reveal new requirements.

## Confirmed Decisions

- **Type:** a Claude Code / Codex-style coding agent.
- **Platforms:** Windows, macOS, and Linux.
- **Language and runtime:** C# on .NET 10.
- **UI:** Avalonia desktop application, with a WebAssembly (browser) target as a later step (see Desktop Application Track).
- **LLM providers:** every major provider is planned; GapGPT is the first implementation.
- **Name:** MTPR Agent (repository: `MTPR.agent`; namespaces: `MTPR.Agent.*`).
- **License:** Apache License 2.0 (`LICENSE` and `NOTICE` files added in M0).

---

# M0 — Project Foundation

### Goal

Create the initial .NET solution and establish the architectural foundation.

### Deliverables

- [x] Create repository `MTPR.agent`
- [x] Create .NET solution
- [x] Define initial project structure
- [x] Define coding standards
- [x] Configure Git
- [x] Add basic documentation
- [x] Add test project
- [x] Establish CI build
- [x] Define initial abstractions
- [x] Verify build and tests on Windows, macOS, and Linux
- [x] Apply Apache-2.0 license (`LICENSE`, `NOTICE`)

### Expected Result

A clean, buildable and testable .NET solution ready for agent development.

---

# M1 — LLM Integration

### Goal

Create a provider-independent LLM abstraction.

### Deliverables

- [x] Define LLM request/response model
- [x] Define `ILanguageModel`
- [x] Implement first LLM provider (GapGPT)
- [x] Implement remaining providers incrementally (OpenAI, Anthropic, OpenAI-compatible, Google, local models)
- [x] Support local model execution
- [x] Implement conversation context
- [x] Implement system instructions
- [x] Add basic error handling
- [x] Add unit tests

### Expected Result

The application can communicate with an LLM without coupling the agent core to a specific provider.

---

# M2 — Tool System

### Goal

Allow the LLM to interact with the development environment through controlled tools.

### Initial Tools

- [x] File read
- [x] File write
- [x] File search
- [x] Directory listing
- [x] Command execution
- [x] Git status
- [x] Git diff

### Deliverables

- [x] Define tool abstraction
- [x] Implement tool registry
- [x] Implement tool invocation
- [x] Implement tool result model
- [x] Add validation
- [x] Add execution restrictions
- [x] Add tool tests

### Expected Result

The LLM can inspect and modify a real repository through controlled capabilities.

---

# M3 — Agent Execution Loop

### Goal

Transform the LLM + tools into an actual coding agent.

### Execution Flow

```text
Task → Reason → Select Tool → Execute Tool → Observe Result → Reason Again → Continue
```

### Deliverables

- [x] Implement agent loop
- [x] Implement tool-call handling
- [x] Maintain execution state
- [x] Handle tool failures
- [x] Detect completion
- [x] Add iteration limits
- [x] Add cancellation
- [x] Add execution logging

### Expected Result

The agent can autonomously perform a multi-step coding task.

---

# M4 — Repository Intelligence

### Goal

Enable the agent to understand .NET repositories more effectively.

### Deliverables

- [x] Repository scanner
- [x] Solution detection
- [x] Project detection
- [x] Dependency discovery
- [x] Source tree analysis
- [x] Test project detection
- [x] Git repository analysis
- [x] Initial Roslyn integration

### Expected Result

The agent can build a structured understanding of a .NET repository before modifying it.

---

# M5 — Autonomous Coding

Status: complete within the scope and accepted limitations below.

### Goal

Provide the infrastructure to implement, build, test, diagnose and repair development tasks in supported .NET project scenarios, with bounded execution and observable outcomes.

### Workflow

```text
Task → Inspect Repository → Plan → Implement → Build → Test → Diagnose → Repair → Validate
```

### Deliverables

- [x] Task planning
- [x] Code implementation
- [x] Automatic build
- [x] Automatic test execution
- [x] Compilation-error diagnosis
- [x] Test-failure diagnosis
- [x] Automatic repair loop
- [x] Completion criteria

### Expected Result

In defined sample projects, the agent workflow can apply changes, run real builds and tests, repair a build or test failure, and report completion or a reason for stopping. Acceptance is demonstrated with scripted model responses; the model's ability to complete tasks autonomously remains unverified until live-model evaluation after the desktop application is complete.

### Exit criteria and accepted limitations

- The real-dotnet integration tests exercise build repair, test repair, and repair of production code against an independent unchanged acceptance test.
- Successful completion requires a passing build and at least one passing test after changes, matching targets, and evaluated source membership for supported project targets. An unavailable evaluator or unsupported solution source membership cannot silently verify a change.
- Iteration limits, cancellation and failure outcomes are tested. Each production assembly has 100% line and branch coverage in its corresponding coverage report using the repository coverage settings.
- Solution source membership, complex project-reference graphs, multi-targeted references and changes to compiler inputs by custom targets are follow-up work. Evaluated MSBuild items and passing tests do not prove arbitrary task requirements or actual compiler inputs.
- Live-model end-to-end verification is deferred until the desktop application is complete and is not an M5 gate.

---

# M6 — Git Integration

### Goal

Make Git a first-class capability of the agent.

### Deliverables

- [x] Git status
- [x] Git diff
- [x] Git log
- [x] Branch awareness
- [x] Change summary
- [x] Commit generation
- [x] Commit message generation
- [x] Optional automatic commit

### Expected Result

The agent can manage its changes safely within a Git workflow.

---

# M7 — Code Review

Status: complete within the scope and accepted limitations below. All deliverables are implemented and tested with 100% line and branch coverage; CI validates independent review, change capture and policy enforcement on Ubuntu, Windows and macOS.

### Goal

Add an independent review phase before completing a task.

### Deliverables

- [x] Change analysis
- [x] Code quality review
- [x] Test coverage review
- [x] Potential regression detection
- [x] Architecture review
- [x] Review report

### Expected Result

The agent does not simply generate code; it evaluates its own work before declaring completion.

The review gate produces a report and requires a complete review without errors before completion; a new change or test run invalidates the previous report. The current implementation collects Git change content, captures coverage from an isolated test-run directory, and sends task requirements, changes and current coverage evidence to a separate model invocation. Context independence does not imply a different model provider or weights.

### Scope and accepted limitations

1. **Independent substantive review**: a separate model invocation receives the task requirements, change content and verification evidence in a fresh context, without the author's reasoning or first-pass findings. The invocation may use the same model and does not provide independence of provider or weights. Binary changes cannot currently be substantively reviewed and leave the review incomplete. The existing second-pass heuristics do not satisfy this definition.

2. **Change inputs and evidence**: capture the initial Git commit before the first modifying tool, then collect changes committed since that baseline, staged and unstaged patches, and untracked, non-ignored file bytes separately. A second capture detects concurrent changes, and completion checks the captured input again. Missing baselines, unknown or ignored task paths, untracked files larger than 4 MiB and paths through symbolic links prevent complete review. Findings retain actual static-analysis or coverage-report provenance; a category, matching file or repeated heuristic is not independent confirmation. Each test run's TRX result must identify its own coverage attachment; missing or ambiguous attachments prevent review completion.

3. **Incomplete review policy**: completion is blocked when a required input, analysis or the separate review is missing, fails, is truncated or becomes stale. Report the reason and permit retry.

4. **Coverage and end-to-end validation**: coverage is captured from a unique test-run directory and matched to current changes and changed source files. Projects must support the XPlat Code Coverage collector. The end-to-end test uses a real Git repository, build, test process and coverage collector to exercise completion, missing evidence, an incomplete review, a reported regression and changes made after review. A second end-to-end test stages a production file outside the agent tools in a project that the tested target does not reference: the real coverage report omits the file, the review stays incomplete and completion is blocked until a real test covers the file. A third end-to-end test does the same for a file that the report lists without any executed line. A fourth confirms that C# files without executable code, which a coverage report cannot list, need no coverage entry. A fifth runs the whole agent loop as it is assembled in production and shows that completion is rejected until the change is reviewed. The model response is simulated in every test, and the source-membership evaluator in all but the last one; validation with a real model provider remains outstanding and is not an M7 gate. CI's aggregate coverage gate does not establish provider behavior.

### Exit Criteria for M7

- [x] All deliverables implemented and tested
- [x] 100% line and branch coverage on Core analyzers (100% line/branch/method coverage)
- [x] CI workflow correctly generates and uploads coverage reports
- [x] Independent substantive review with complete, current inputs
- [x] End-to-end validation of the independent review and incomplete-review policy
- [x] Documentation updated with validated implementation details

---

# M8 — Extension System

### Goal

Make the agent extensible without modifying its core.

### Deliverables

- [ ] Extension abstraction
- [ ] Plugin discovery
- [ ] Plugin lifecycle
- [ ] Extension-provided tools
- [ ] Extension-provided context
- [ ] Extension configuration
- [ ] Extension isolation

### Expected Result

Third-party or domain-specific capabilities can be added independently.

---

# M9 — MTPR Extension

### Goal

Integrate MTPR as the first major agent extension.

### Potential Capabilities

- [ ] MTPR project metadata reader
- [ ] MTPR project model integration
- [ ] Metadata-aware code generation
- [ ] Architecture-aware planning
- [ ] MTPR-specific tools
- [ ] Metadata validation
- [ ] MTPR workflow automation

### Expected Result

The generic coding agent gains advanced metadata-driven software engineering capabilities through an extension rather than core coupling.

---

# M10 — Advanced Context

### Goal

Improve repository and knowledge retrieval.

### Potential Capabilities

- [ ] Semantic code search
- [ ] Symbol indexing
- [ ] Dependency graph
- [ ] Documentation indexing
- [ ] Architecture knowledge
- [ ] Conversation memory
- [ ] Optional RAG

### Important Principle

RAG should be introduced only where retrieval from large external or project knowledge sources provides measurable value.

Code understanding should remain primarily tool- and structure-driven.

---

# M11 — Autonomous Software Engineering

### Goal

Move beyond individual coding tasks.

### Potential Capabilities

- [ ] Multi-file feature implementation
- [ ] Refactoring
- [ ] Bug investigation
- [ ] Regression fixing
- [ ] Test generation
- [ ] Migration assistance
- [ ] Dependency upgrades
- [ ] Pull request preparation
- [ ] Long-running tasks
- [ ] Task checkpoints

### Expected Result

The agent behaves increasingly like an autonomous software engineer rather than a code-generation assistant.

---

# M12 — Production Readiness

### Goal

Prepare the agent for real-world usage.

### Deliverables

- [ ] Security model
- [ ] Sandbox execution
- [ ] Permission system
- [ ] Resource limits
- [ ] Audit logging
- [ ] Cost/token tracking
- [ ] Performance monitoring
- [ ] Robust error recovery
- [ ] Configuration management
- [ ] Documentation
- [ ] End-to-end test suite

---

# Desktop Application Track

Runs in parallel with the agent milestones. Each step should give the user a usable desktop capability.

### D1 — Desktop Shell

- [ ] Avalonia application running on Windows, macOS, and Linux
- [ ] Open a repository folder
- [ ] Settings screen (provider, API key, model)

### D2 — Agent Chat UI

- [ ] Chat view connected to the agent loop
- [ ] Live display of tool calls and results
- [ ] Approval prompts for file writes and commands
- [ ] Session history

### D3 — WebAssembly Target *(scope to confirm)*

- [ ] Run the Avalonia UI in the browser via WebAssembly

---

# Guiding Principles

1. **Agent first, chatbot second.**
2. **Tools are capabilities; the LLM is the reasoning engine.**
3. **Keep the core independent of MTPR.**
4. **Prefer structured code intelligence over blindly embedding source code.**
5. **Validate generated code through build and tests.**
6. **Every autonomous action should be observable.**
7. **Fail safely and recover explicitly.**
8. **Keep LLM providers replaceable.**
9. **Introduce complexity only when experiments justify it.**
10. **Each milestone should produce a measurable capability.**

---

# Current Target

The immediate target is:

> Build a minimal .NET coding agent capable of receiving a coding task, inspecting a repository, modifying files, running `dotnet build` and `dotnet test`, diagnosing failures, and iterating until the task succeeds or the agent reaches its execution limits.

Everything beyond this target should be treated as incremental evolution rather than a prerequisite.
