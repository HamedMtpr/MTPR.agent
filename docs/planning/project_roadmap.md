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

Status: complete within the scope and accepted limitations below. All deliverables are implemented and tested with 100% line and branch coverage; CI validates discovery, loading, isolation and the end-to-end extension scenario on Ubuntu, Windows and macOS.

### Goal

Make the agent extensible without modifying its core.

### Deliverables

- [x] Extension abstraction
- [x] Plugin discovery
- [x] Plugin lifecycle
- [x] Extension-provided tools
- [x] Extension-provided context
- [x] Extension configuration
- [x] Extension isolation

### Expected Result

Third-party or domain-specific capabilities can be added independently.

An extension is a folder with a manifest and assemblies. It is built outside this solution and installed by copying. The host discovers the installed extensions, starts each one in a load context of its own with its validated settings, and adds its tools and its context to the agent. The core names no extension.

### Scope and accepted limitations

1. **Extension contract**: an extension is started with a context from the host and returns its tools and context providers. It is stopped when the host disposes the extension manager. The manifest names the entry assembly, the entry type and the API version, and a manifest for another API version is rejected before any code is loaded. There is no separate package for the API; extensions compile against the core assembly. Extensions are started once per manager, without dependencies between them and without reloading a single extension.

2. **Tools and context**: a tool name carries the identifier of its extension, so it cannot collide with a built-in tool or with a tool of another extension. A tool that declares that it changes the workspace discards the build, test and review results of a coding task. A change that is not declared is still found by the review of M7, which reads the changes from Git. Context is collected once per run, attributed to its extension, limited in size and appended to the instructions of the agent. The independent reviewer does not receive it.

3. **Isolation**: isolation protects the agent against faulty extensions, not against hostile ones. Each extension has a load context and libraries of its own, every call into an extension has a time limit, and a failure is recorded for that extension only. Extensions run in the process of the agent with its permissions, and a call that exceeds its time limit is abandoned, not stopped. Extensions are never loaded from the workspace; this check compares paths as text. M12 decides the calls of the tools of an extension with its permissions and starts commands in a sandbox; the code of an extension itself is still not isolated.

4. **Loading**: the dependencies of an extension are the assemblies next to its entry assembly. The dependency files of the SDK are not read, so native libraries, satellite resources, and assets for a runtime identifier that lie elsewhere are not loaded. A host without dynamic loading, such as the planned WebAssembly target, must supply its own discovery and loader behind the same interfaces.

5. **Validation**: an end-to-end test builds an extension with a library of its own outside the solution with the real SDK, installs it, and runs the coding agent as it is assembled in production. The extension generates code after the approval of the user, completion is rejected until the change was built, tested and reviewed, and is then accepted. The model is scripted in every test; validation with a real model provider remains outstanding and is not an M8 gate.

### Exit Criteria for M8

- [x] All deliverables implemented and tested
- [x] 100% line and branch coverage
- [x] An extension that is built outside the solution is discovered, configured, started and used by the coding agent without a change to the core
- [x] A failing extension does not stop the agent or the other extensions
- [x] Documentation for extension authors and hosts
- [x] Build, tests and coverage gate pass in CI on Ubuntu, Windows and macOS

---

# M9 — MTPR Extension

Status: deferred. The implementation of M9 is postponed until the MTPR project is complete. Development continues with M10, which does not depend on M9. The extension system of M8 remains the place where MTPR is integrated.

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

Status: complete within the scope and accepted limitations below. All capabilities are implemented and tested with 100% line and branch coverage; CI validates the indexes, the memory, the measured search quality and the end-to-end scenario on Ubuntu, Windows and macOS.

### Goal

Improve repository and knowledge retrieval.

### Capabilities

- [x] Semantic code search
- [x] Symbol indexing
- [x] Dependency graph
- [x] Documentation indexing
- [x] Architecture knowledge
- [x] Conversation memory
- [x] Optional RAG

### Important Principle

RAG should be introduced only where retrieval from large external or project knowledge sources provides measurable value.

Code understanding should remain primarily tool- and structure-driven.

### Expected Result

The agent finds declarations, documentation and dependencies through indexes instead of reading whole files, and a run starts with the structure of the workspace and with what earlier runs left behind.

The host creates the knowledge of a workspace and passes it to the agent, as it does with the extensions of M8. The knowledge adds tools that look up symbols, search code and documentation, and return the dependency graph and the architecture. It adds the architecture, the memory and, when the host enables it, the documentation that matches the task to the instructions of every run. It records the outcome of every run for the runs that follow. Without it the agent works as before.

### Scope and accepted limitations

1. **Indexes**: the symbol index lists the types and members of the C# files with their signature and documentation summary, and the documentation index lists the sections of the Markdown files of the workspace and of knowledge directories outside it. Both are derived from the files on every query and are never stored, so they follow every change; only changed files are processed again. Symbols are read from the syntax without compilation: this works on code that does not build, but names are not resolved, so the index cannot answer who calls a method. Files beyond the limits on number and size are not indexed.

2. **Search**: code and documentation are found by the words of a description or a question, ranked by relevance. Identifiers are split into their words and every word is reduced to its stem, so that an action finds the code that is named after it. The search finds another form of a word but not another word for the same thing, and the stem rules follow English. There are no embeddings and no model is involved; a host can replace the documentation index.

3. **Structure**: the dependency graph is built from the project references as they are written, without evaluating the project files. It gives the build order, the layers, the transitive dependencies and dependents, missing references and one dependency cycle. The architecture adds the namespaces with their size and their imports, which come from the using directives of the files.

4. **Memory**: notes that the agent stores on purpose and the outcome of every run are kept in one file outside the workspace, with a limit on the number of entries. A run starts with the entries that match its task and with the latest ones. A file that cannot be understood is never overwritten. The memory is plain text, there is no tool that removes a note, and it is not safe for concurrent writers. The conversation inside a run is not shortened or summarized.

5. **Retrieval**: adding the documentation that matches the task to the instructions is off by default, because it spends context in every run. The search tool returns the same sections when the model asks for them.

6. **Validation**: the search quality is measured on a fixed workspace with labelled questions that use other word forms than the answers. An end-to-end test runs the coding agent as it is assembled in production on a real project: the model finds code through the indexes, the index follows its change, a note does not invalidate the review, and a second agent starts with the outcome and the note of the first. The model is scripted in every test; validation with a real model provider remains outstanding and is not an M10 gate.

### Exit Criteria for M10

- [x] All capabilities implemented and tested
- [x] 100% line and branch coverage
- [x] The knowledge tools answer questions about a workspace through the tool registry and the tool executor of the agent, and the indexes follow the changes of the agent
- [x] The search quality is measured on labelled questions
- [x] A later run starts with the outcome and the notes of an earlier run
- [x] Documentation for hosts
- [x] Build, tests and coverage gate pass in CI on Ubuntu, Windows and macOS

---

# M11 — Autonomous Software Engineering

Status: complete within the scope and accepted limitations below. All capabilities are implemented and tested with 100% line and branch coverage; CI validates the tools, the evidence of every kind of task, the checkpoints and the end-to-end scenarios on Ubuntu, Windows and macOS.

### Goal

Move beyond individual coding tasks.

### Capabilities

- [x] Multi-file feature implementation
- [x] Refactoring
- [x] Bug investigation
- [x] Regression fixing
- [x] Test generation
- [x] Migration assistance
- [x] Dependency upgrades
- [x] Pull request preparation
- [x] Long-running tasks
- [x] Task checkpoints

### Expected Result

The agent behaves increasingly like an autonomous software engineer rather than a code-generation assistant.

The host gives the agent an engineering task: a description, the kind of the work and the target that verifies it. The kind selects the workflow that the agent follows and the evidence that completion needs, on top of the build, the tests and the review of a coding task. A bug has to be reproduced by a test that passes at the end, a refactoring has to keep the tests that passed before its first change, a feature has to finish its plan, and a dependency upgrade has to be recorded. The agent edits parts of files, moves and deletes files, reads the history of the code, finds the uses of a name and the code that no test executes, changes package versions, and prepares a pull request from what was verified. The state of the task is saved after every iteration, so a task that was interrupted or that reached a limit is continued by a later run. A task without a kind runs as a coding task.

### Scope and accepted limitations

1. **Kinds and evidence**: a task is a feature, a refactoring, a bug fix, a regression fix, test generation, a migration, a dependency upgrade or a general task. The host names the kind; the agent does not derive it from the description. The evidence comes from what the tools recorded and never from what the model says. A reproduction is a test that failed during the task: the agent cannot know that it failed because of the bug. A lost test is noticed by the number of tests, not by their names.

2. **Baseline**: for a refactoring, a migration, a dependency upgrade and test generation the tests of the target run before the first iteration. When they do not pass, the task is not started. Completion compares the baseline with the latest run of the same target since the last change. Tests that fail at random can stop a task or block its completion.

3. **Tools**: a part of a file is changed by its exact text, and files are moved and deleted, always after approval. A test filter runs single tests as evidence without verifying anything. Git shows a commit, names the commit of every line, compares with a revision and creates a branch. The uses of a name are found in the syntax of the C# files without resolving names. The untested code comes from the coverage of the last passing run of every test. The package tools read and change versions where they are written; they know nothing about the versions that exist, about vulnerabilities and about lock files.

4. **Pull request**: the title and the summary come from the agent, and the rest of the description is composed from the evidence of the task and from Git. A host can require it for completion. Nothing is pushed and no pull request is opened.

5. **Long-running tasks**: the host sets the limit on iterations and can limit the characters of the conversation. Old long messages are then shortened; nothing is summarized, and the limit counts characters, not tokens. Progress notes keep what matters beyond the conversation.

6. **Checkpoints**: one file per task outside the workspace holds the plan, the notes, the changed paths, the test runs, the package upgrades, the pull request and the outcome of the latest run. A new run continues from it with the evidence of the earlier runs; the build, test and review results are established again and the conversation is not kept. The files of the workspace are not part of a checkpoint and are not rolled back. One process works on a task at a time.

7. **Completion of structural changes**: the rule of M5 that the target has to cover every changed path now accepts a deleted or moved source file, a file of a referenced project and a file that projects inherit, when the target still builds the project concerned.

8. **Validation**: two end-to-end tests run the engineering agent as it is assembled in production on a real project with the real compiler, test runner and Git. In the first a bug is reproduced, the task is continued by a new runner after the iteration limit, and the pull request is prepared from a branch with a commit. In the second a refactoring starts from the baseline, and the loss of a test is rejected until the test is restored. The model is scripted in every test; validation with a real model provider remains outstanding and is not an M11 gate.

### Exit Criteria for M11

- [x] All capabilities implemented and tested
- [x] 100% line and branch coverage
- [x] Every kind of task has a workflow and evidence that completion requires
- [x] Completion is rejected end to end when the evidence is missing: a bug fix without its cause, and a refactoring that lost a test
- [x] A task that reached its iteration limit is continued by a new runner from its checkpoint and completes
- [x] A pull request is prepared from the evidence of the task
- [x] Documentation for hosts
- [x] Build, tests and coverage gate pass in CI on Ubuntu, Windows and macOS

---

# M12 — Production Readiness

Status: complete within the scope and accepted limitations below. All deliverables are implemented and tested with 100% line and branch coverage; CI validates the permissions, the sandbox, the limits, the audit log, the configuration and the end-to-end suite on Ubuntu, Windows and macOS.

### Goal

Prepare the agent for real-world usage.

### Deliverables

- [x] Security model
- [x] Sandbox execution
- [x] Permission system
- [x] Resource limits
- [x] Audit logging
- [x] Cost/token tracking
- [x] Performance monitoring
- [x] Robust error recovery
- [x] Configuration management
- [x] Documentation
- [x] End-to-end test suite

### Expected Result

A host can let the agent work on a repository that nobody reviewed first, without a person watching, and can show afterwards what it did.

The host reads the settings of the agent from files outside the workspace and from the environment, and the agent does not start with a setting that cannot be used. Permissions decide for every tool call whether it runs, runs after the user approved it, or does not run. The commands of the agent start only as the listed programs, inside the workspace, and without the environment variables that hold the keys of the host. No file tool reaches a file outside the workspace, also not through a link. A run stops when its time, its model calls, its tokens, its cost or its tool calls are used up, and an engineering task is continued afterwards. A model call that fails for a passing reason is tried again, and every run ends with an outcome. The outcome carries what the run used and what it cost, the same numbers are published as measurements, and an audit log records every step in a form that shows later whether the record was changed. An agent without these options behaves as before.

### Scope and accepted limitations

1. **Security model**: the host and the user are trusted; the model and the content of the workspace are not. Workspace confinement, the command policy and the approval of the user hold for every agent; permissions, secrets, limits and the audit log are added by the production options, and the sandbox by the command runner. The layers do not judge whether a change is right, and they do not isolate the code of an extension.

2. **Sandbox**: a command is one of the listed programs, starts in the workspace, inherits only the listed environment variables, has a time limit, and keeps a bounded part of its output. The agent does not isolate a process by itself: a host that needs an isolation of the operating system configures a launcher, and the examples of launchers in the documentation are not tested. Without one a command runs code of the workspace with the rights of the user and can use the network. The memory and the processor time of a command are not limited.

3. **Permissions**: four modes and rules by tool, by kind of access and by a pattern for the path, the command line or the Git operation. The most restrictive rule that describes a call decides. The rules for reading cover the tools that read a file by its path and the search for text; they do not cover the indexes of the knowledge, the output of Git and the output of commands. An approval request of an extension that the host started itself reaches the user directly. In the read-only mode a coding run that changed nothing completes with its answer; an engineering task cannot complete in that mode.

4. **Resource limits**: limits on the duration, the model calls, the tokens, the cost and the tool calls of a runner, and on the size of a tool result. They are checked between steps, so a run exceeds a limit by what its last step used. A run that reached a limit ends with an outcome of its own, and its task is continued by a new runner with a new budget.

5. **Cost and tokens**: the tokens are what the provider reports; they are estimated from the length of the text when a provider reports none. The prices come from the host, and a cost without a price is reported as unknown. The cost is not an invoice: tokens of an attempt whose answer was lost are not counted.

6. **Monitoring**: counters and durations of runs, model calls, tool calls, commands and permission decisions are published through the metrics of .NET. The host collects them; the agent has no exporter and no traces.

7. **Error recovery**: a model call is tried again with growing waits when it failed for a passing reason, and the wait that a provider asks for is used. A stream is not retried, and there is no second model to fall back to. A failure of the model call or inside the loop ends the run as failed instead of leaving it as an exception.

8. **Audit log**: one file per start of the host, outside the workspace, with one entry per line that carries the hash of the entry before. A changed, removed or inserted entry is found by the verification. Without a key the chain can be rewritten by whoever can rewrite the whole file, and a log that was cut off at its end is noticed only by a host that kept the hash of its last entry. The log records calls with shortened arguments, not the content of files or the conversation. When it cannot be written, the run stops.

9. **Secrets**: the values that the host names, or the values of its environment variables whose names look like the names of secrets, are removed from tool results, from the execution log and from the audit log. A secret in another form, and a secret that the host does not know, are not recognized.

10. **Configuration**: JSON files in the order of the host, environment variables for single values, one check that reports every problem. A configuration file inside the workspace is rejected. Rules, prices and lists cannot be set by environment variables.

11. **Validation**: four end-to-end tests run the agent the way a host runs it, with the configuration read from files, the commands in the sandbox and the audit log in a file, on a real project with the real compiler, test runner and Git. A coding task runs under the configuration and leaves a record that is verified; an agent that only reads changes nothing; an engineering task stops at its cost limit and is continued by a host that raises it; and the agent stays inside the workspace although its permissions allow everything. The model is scripted in every test; validation with a real model provider remains outstanding and is not an M12 gate.

### Exit Criteria for M12

- [x] All deliverables implemented and tested
- [x] 100% line and branch coverage
- [x] A call that the permissions deny does not run, end to end, and the user is asked only for what the permissions leave to the user
- [x] The commands of a run start in the sandbox on Ubuntu, Windows and macOS, and a test of the sample project shows that they do not see the key of the provider
- [x] A run that used up its cost limit ends with an outcome, and its task is continued by a new runner and completes
- [x] The audit log of a real run is verified, and a changed entry is found
- [x] A path through a link that leads out of the workspace is refused by every file tool, and the search does not follow it
- [x] Documentation for contributors, and for the people who deploy, operate and monitor the agent
- [x] Build, tests and coverage gate pass in CI on Ubuntu, Windows and macOS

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
