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
- **Validation before the UI:** the agent is validated with a real language model (M14) before the desktop application is built on it. A provider simulator (M13) stands in for the providers, so this needs no paid API.
- **Architecture of the application:** the agent runs as a service (M15). The desktop application and the browser UI are clients of the service and do not contain the agent.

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

1. **Kinds and evidence**: a task is a feature, a refactoring, a bug fix, a regression fix, test generation, a migration, a dependency upgrade or a general task. The host names the kind; the agent does not derive it from the description. The evidence comes from what the tools recorded and never from what the model says. A reproduction is a test that failed during the task: the agent cannot know that it failed because of the bug. Since D2 a test is known by its assembly, its method and its case and not by its name alone, so another test of its name does not stand for it. A lost test is noticed by the number of tests, not by their names.

2. **Baseline**: for a refactoring, a migration, a dependency upgrade and test generation the tests of the target run before the first iteration. When they do not pass, the task is not started. Completion compares the baseline with the latest run of the same target since the last change. Since D2 the file system decides which project a target names, so a run counts for the baseline however its target is written, and a run of another project never does. Tests that fail at random can stop a task or block its completion.

3. **Tools**: a part of a file is changed by its exact text, and files are moved and deleted, always after approval. A test filter runs single tests as evidence without verifying anything. Git shows a commit, names the commit of every line, compares with a revision and creates a branch. The uses of a name are found in the syntax of the C# files without resolving names. The untested code comes from the coverage of the last passing run of every test. The package tools read and change versions where they are written, since D2 also where an MSBuild property holds them; they know nothing about the versions that exist, about vulnerabilities and about lock files.

4. **Pull request**: the title and the summary come from the agent, and the rest of the description is composed from the evidence of the task and from Git. A host can require it for completion. Nothing is pushed and no pull request is opened.

5. **Long-running tasks**: the host sets the limit on iterations and can limit the characters of the conversation. Old long messages are then shortened; nothing is summarized, and the limit counts characters, not tokens. Progress notes keep what matters beyond the conversation.

6. **Checkpoints**: one file per task outside the workspace holds the plan, the notes, the changed paths, the test runs, the package upgrades, the pull request and the outcome of the latest run. A new run continues from it with the evidence of the earlier runs; the build, test and review results are established again and the conversation is not kept. The files of the workspace are not part of a checkpoint and are not rolled back. One process works on a task at a time.

7. **Completion of structural changes**: the rule of M5 that the target has to cover every changed path now accepts a deleted or moved source file, a file of a referenced project and a file that projects inherit, when the target still builds the project concerned.

8. **Validation**: two end-to-end tests run the engineering agent as it is assembled in production on a real project with the real compiler, test runner and Git. In the first a bug is reproduced, the task is continued by a new runner after the iteration limit, and the pull request is prepared from a branch with a commit. In the second a refactoring starts from the baseline, and the loss of a test is rejected until the test is restored. D2 added four more: the tests of another project do not stand for the baseline, and the fix of a bug is shown neither by another test of the same name, nor by a success from before the failure, nor by a file that was written again with the content that it had. The model is scripted in every test; validation with a real model provider remains outstanding and is not an M11 gate.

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

8. **Audit log**: one file per start of the host, outside the workspace, with one entry per line that carries the hash of the entry before. A changed, removed or inserted entry is found by the verification. Without a key the chain can be rewritten by whoever can rewrite the whole file, and a log that was cut off at its end is noticed only by a host that kept the hash of its last entry. The log records calls with shortened arguments, not the content of files or the conversation. When it cannot be written, the run stops, and it has failed, whatever it reached.

9. **Secrets**: the values that the host names, or the values of its environment variables whose names look like the names of secrets, are removed from tool results, from the execution log and from the audit log. A provider removes the key of its request from what its service says about a failure. A secret in another form, and a secret that the host does not know, are not recognized.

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

# M13 — Provider Simulator

Status: complete within the scope and accepted limitations below. All deliverables are implemented and tested with 100% line and branch coverage; CI validates the simulator with every provider of the agent on Ubuntu, Windows and macOS. M13 comes before the live validation of M14, the agent service of M15 and the Desktop Application Track, and all of them use it. The simulator stands in for every provider that the agent supports, so the agent is tested through its real provider calls without a paid API.

### Goal

Stand in for the providers of the agent, so that the agent is tested through the calls that it really sends.

### Deliverables

- [x] Simulator service
- [x] Chat completions protocol
- [x] Anthropic protocol
- [x] Google protocol
- [x] Streamed answers
- [x] Exchange store
- [x] Responder interface
- [x] Recording and replay
- [x] Simulated failures
- [x] Documentation

### Expected Result

A developer starts the simulator and gives a provider of the agent its address. The provider sends its requests as it sends them to the real service, and it gets answers in the format of that service, complete or as a stream. Where an answer comes from is a setting of the simulator: a responder writes it, a recorded run supplies it, or the script of a test does. The requests and the answers are kept in a database, so a run is found again, replayed and counted. The agent, the service of M15 and the desktop application are developed and tested against the simulator, without a key and without a payment.

### Scope and accepted limitations

1. **Protocols**: the three protocols that the providers of the agent speak. The chat completions protocol serves OpenAI, GapGPT, OpenAI-compatible services and local servers such as Ollama, which the agent reaches through the same protocol. The Messages protocol serves Anthropic, and the generate-content protocol serves Google. Every provider has a path of its own on the address of the simulator. For each protocol the simulator checks a request as the service would: its path, the way the key is sent, and the form of its body. It answers a complete call and a streamed call. A message is a text; a request with another kind of content is rejected, and so the simulator does not know the tool calls and the images of a service. Any key and any model name are accepted, and a field that a protocol does not know is ignored.

2. **Where an answer comes from**: a responder, a recording or a script. With a responder the call waits until the answer is there or a time limit passes, and it is given up when its caller goes away. With a recording the simulator supplies the recorded answers in their order, notes a request that is not the recorded one, and refuses it when the replay is strict. A script is a recording that holds only answers, and a test names them in their order. One run is the current one: requests of two tasks that run at the same time are recorded in the same run.

3. **Exchange store**: the requests, the answers and the runs are kept in a SQLite database outside every workspace, through the data library of the .NET platform and without an object mapper. A request is stored as what it adds to the conversation of an earlier request, so the conversation of a run is stored once. One simulator owns a database for as long as it runs. A key is never stored, and a request that a protocol rejects is not stored either.

4. **Responder interface**: a responder asks the simulator for the next request that waits, in full and as the part that is new since the request before, and gives the answer back. It does so through the simulator, with a command or over HTTP, and never through the database file. The responder is an assistant on a real model, a person or a program. One responder answers at a time.

5. **Recording and replay**: every run is recorded. A recording is exported as text and imported again, because a recording that becomes a regression test is kept in the repository, where a change of it can be read: one line of a conversation is one line of the file. Two requests are the same when their conversations are, whatever their line ends and their provider are. A replay expects the requests of its recording in their order, so an agent whose requests depend on the time, on the machine or on chance departs from it.

6. **Simulated failures**: the simulator answers like a provider that is busy or fails: with a status, with a wait that it asks for, late, with an answer that cannot be read, with a connection or a stream that breaks off, and with the refusal of a request that is too long for the model. The context of the simulated model is a setting. The agent tries again what can pass and gives up what cannot, as M12 describes it. One difference showed: the Gemini reference documents the wait of a busy service in the body of its error, and the Google provider of the agent read a wait from a header only, so the agent tried a busy Google again after its own wait. M14 changed that.

7. **Usage**: the simulator reports an estimate of the tokens as the usage of a call, in the form of each protocol, so the limits and the report of M12 work as with a provider. The estimate is the one of the agent, four characters for a token, and not what a service counts. An answer is cut off at the token limit of its request.

8. **A tool, not a part of the product**: the simulator listens on the local machine only, refuses a request that is not one of a local program, and has no login: whoever can start programs on the machine can read its conversations. It is not shipped with the agent, and the agent does not know that it exists. The database is the first one in the repository, and it belongs to the simulator alone. The simulator counts for the coverage gate like the rest of the code.

9. **What a simulator does not show**: the simulator and the providers of the agent are written from the same reading of the public API references. Together they show that the two agree, not that a real service answers in the same way. No request was sent to a real service for this milestone. What was not compared is listed in the operations guide of M13: the texts of errors, which requests a service rejects, the numbers of tokens, the details of a stream, the headers of an answer, the limits of a service, and the services that speak the protocol of OpenAI. It is compared when a key exists.

### Exit Criteria for M13

- [x] Every provider of the agent completes a call and a streamed call against the simulator, through its real HTTP code
- [x] A request waits in the store until a responder answers it, and the answer reaches the agent in the format of its provider
- [x] A recorded run replays to the same outcome, and a recording survives its export as text and its import
- [x] Every simulated failure is handled by the providers and by the recovery of M12 as their documentation says
- [x] No key is stored, and the simulator listens on the local machine only
- [x] The formats follow the public API references, and what was not compared with a real service is listed
- [x] Documentation for running the simulator, for answering as a responder and for recordings
- [x] Build, tests and coverage gate pass in CI on Ubuntu, Windows and macOS

---

# M14 — Live Model Validation

Status: complete within the scope and accepted limitations below. All deliverables are implemented and tested with 100% line and branch coverage, and CI validates them on Ubuntu, Windows and macOS. Every scenario of the set ran with real models that answered blind, in two rounds: an assistant on one model passed all nine scenarios, and chats of an application with six models, relayed by the developer, passed eight of nine. The reports, the results and the recordings of all rounds lie in `evaluation/validation`. What the runs showed in the instructions, the workflows, the review, the tools and the loop is fixed, each defect with a regression test that replays a recording, or it is written down as an accepted limitation. The fixes after the second round were confirmed by replays and by a third blind round on the agent after them: its twelve runs passed, every scenario among them, it confirmed the fix of the review twice, and the mistakes that the other fixes answer did not occur in it. M14 follows the provider simulator of M13 and comes before the agent service of M15 and the Desktop Application Track. Every milestone up to M12 was validated with a scripted model, so how well the agent works with a real model was not known. The service and the desktop application are built on an agent whose behavior with a real model is known. M14 needed no paid API: real models answered through the simulator.

### Goal

Run the agent with a real language model, through the same calls that it sends to a provider, and find out how well it works.

### Deliverables

- [x] Evaluation runner
- [x] Scenario set
- [x] Quality report
- [x] Validation with a real model
- [x] Provider verification
- [x] Fixes for what the live runs show
- [x] Documentation

### Expected Result

A developer runs a scenario with one command. The agent, assembled as a host assembles it in M12, sends its model calls to the simulator of M13, and a real model answers them as the responder. Every scenario has a check that does not rely on what the model says, and the report shows for every run whether the check passed and where the run went wrong. A run that showed a defect is kept as a recording and becomes a regression test. The limitation that every milestone since M5 carries, that behavior with a real model provider is not validated, is replaced by runs with a real model. What stays open is named below.

### Scope and accepted limitations

1. **Evaluation runner**: it runs a scenario through the production composition of M12: configuration, sandbox, permissions, limits and audit log, with the simulator of M13 or with a real provider as the model. It is the first host of the agent in the repository: it assembles the agent by itself, and it creates the provider from its kind, its address, its key and its model. It needs M12 and M13 and nothing of a later milestone. Every run has a directory of its own with its workspace, its result, its recording, its events and its audit log, and no run is replaced. A run that a model reads has a number, and nothing in it names its scenario. Live runs never run in CI; replayed runs do.

2. **Scenario set**: nine small .NET repositories, each with a task and checks that do not rely on what the model says: the build and the tests of the repository, tests that the agent never saw, the expected content of a file, files that have to stay unchanged, facts that an answer has to name, and what the audit log holds. The scenarios cover an answer without a change, a feature with its tests, a bug fix, a refactoring, test generation, a change in several files, a task that needs the knowledge tools, a call that the permissions deny, and a task that is continued after a limit. Every scenario has a sample, a script of answers that solves it, and a test runs every scenario with its sample.

3. **Quality report**: for every run of a scenario whether its checks passed, how the run ended, the iterations, the model calls, the tool calls, those that could not be read or were refused, the final answers that were not accepted, the retries and the duration, and for a scenario that ran several times its rate. The tokens are estimates, and no cost is known, when the simulator answers.

4. **Validation with a real model**: before the blind rounds, the model that wrote the samples answered four scenarios as a responder that knew the agent, to find what a model stumbles over. In the first blind round an assistant on one model, in a conversation without this repository, answered all nine scenarios, and all nine runs passed. Its requests named the scenario to the responder, which the runner no longer does. In the second blind round the developer relayed every request to chats of an application, because the models were reached through that application alone. Six models answered, each scenario with one of them, and eight of the nine runs passed. The run that did not pass had done its work and could not complete it, for the two defects of the review that are named below. Five more runs of that round were given up while the agent waited for an answer; they have no result and are named with the round. A third blind round, planned before it ran, repeated three runs of the second round with their models and ran all nine scenarios with the assistant of the first round, on the agent after the fixes, and all twelve runs passed. It confirmed twice that the reviewer completes the review of the scenario that needs the documentation. The mistakes that the other fixes answer did not occur in it. The runs are few. They show defects and what the agent can do; they do not give a rate.

5. **Provider verification**: the address of the first provider and its answer to a request without authorization are verified against the real service, which costs nothing. A command compares any provider with its service in this way. With a key, the reported usage, the wait that the provider asks for, its time limit and its streams follow; they are not compared yet.

6. **Fixes**: what the runs showed in the instructions, the tool call format, the workflows, the review, the tools, the providers and the loop is fixed, or recorded as an accepted limitation. Every defect that a run showed and that was fixed has a recording in `evaluation/regressions` and a test that replays it.
   - **From M13**: the Google provider did not read the wait that the Gemini reference documents in the body of an error, and the agent built its messages with the line ends of the system that it ran on.
   - **From the provider verification**: a model call that failed was reported with its status alone, although the service says what is wrong.
   - **From the runs with a responder that knew the agent**: a run that only reads was given the workflow of a change; the workflow did not name the target that completion can verify; the reviewer did not know which calls the host had refused; and the request to the reviewer escaped the characters of a change, while a review in a code fence could not be read.
   - **From the first blind round**: on Windows the output of a command reached the model with other characters in place of every letter outside of ASCII, and a search returned the files that a build had written. A search that skipped every file whose name starts with a dot on Linux and macOS was found while the search was changed, and has tests of its own.
   - **From the second blind round**: the reviewer was not given what the agent had looked up in the documentation and called its input insufficient; the agent was not told what the reviewer found missing; a final answer that was not accepted was refused in the same words up to the iteration limit; a tool call in the markup of another tool protocol was taken for a final answer; a tool that does not exist was answered with its name alone, or by the permissions; and a path of the wrong kind was answered in the words of the system.

7. **The reference**: the recordings of all three rounds are kept with their reports, and they answer the agent again without a model. On the agent after all fixes the replay of the first round passes all nine scenarios, and the replay of the second passes seven. Its other two end as failed at the third final answer in a row that the agent does not accept, which is what the agent does since that round. One of the two had passed in the round, after nine such answers: a model that recovers that late is now cut short, and the number is a setting. A recording answers whatever it is asked, so a replay cannot show that the reviewer now accepts the work of the run that did not pass. One run with a responder that knew the agent showed it: the first answers of the round again, and a reviewer that read what the agent had looked up and called the review complete. The third blind round shows it with models that never saw the agent, for every scenario, and its twelve recordings replay to their outcomes. A workflow that is started by hand replays all three rounds and compares every run with a reference file.

8. **Accepted limitations of the agent** that the runs showed:
   - A rule of the permissions that protects a path holds for the file tools. A command that is allowed or approved can change the file; a check for unchanged files shows such a run.
   - The independent reviewer is given the task, the change, what was verified and what a search of the documentation returned. It does not see what the agent read in any other way, and the searches of a run are not kept in a checkpoint.
   - The coverage reports the field of a `const decimal` as a line that never ran, and the tool for untested code names it.
   - A limit that is used up while the independent reviewer is asked is first reported to the model as a review that failed.
   - The completion check refuses a plan with an unfinished step, also when that step is the completion itself.
   - A final answer that quotes a tool call of the agent in JSON or in markup is answered as a tool call that cannot be read.

9. **What M14 does not show**: an answer that comes through a responder is not an answer of the service of a provider. The instructions reach the responder as text, an assistant or a chat application that answers has instructions and tools of its own, and nothing is known about the real tokens and their price. In the second round the chat application gave one model a sandbox of its own, and the model did part of its work there. The limits and the failures of a real service are simulated, not met. Every scenario ran once in a round, so there is no rate. The baseline with an API, which gives rates with a low-cost model under a cost limit, is not measured at this stage; it follows at the end of M15. Public benchmarks, languages other than C# and a comparison of providers are not in scope.

### Decisions

- **The blind responder** is an assistant on a real model in a conversation of its own, or a chat of an application to which a person relays. It gets the requests of the agent and a short set of rules, and nothing of this repository. The developer operates it, and the report of the validation names the model.
- **The runner** is a console program of the repository. Tests replay what it records.
- **The baseline with an API** is not measured at this stage. It follows at the end of M15, with the model DeepSeek V4.1 Flash through the API of GapGPT.
- **CI**: one workflow builds the solution and runs every test once on Ubuntu, Windows and macOS, and enforces 100% line and branch coverage on each. It replaces the cross-platform workflow and the coverage workflow, which built and tested the solution on Ubuntu twice.
- **The replay of the rounds** is a workflow that is started by hand, not a part of the CI of a push or a pull request.
- **The SDK**: CI installs the newest .NET 10 SDK, and the repository pins none with a `global.json`, so the newest SDK of a runner builds the solution.

### Exit Criteria for M14

- [x] A scenario runs with one command through the provider simulator, without a key
- [x] Every scenario of the set ran at least once with a real model that answered blind. Every run that ended is in the report of its round, and the runs that were given up are named with it
- [x] Every defect that a run showed and that was fixed has a regression test that replays a recording
- [x] The scenarios ran again after the fixes, as replays of the answers of every round and in a third blind round, and the result is recorded as the reference for later milestones
- [x] The address of the first provider is verified against its real service
- [x] Documentation for running the scenarios, for a validation with a responder and for reading the report
- [x] Build, tests and coverage gate pass in CI on Ubuntu, Windows and macOS

---

# M15 — Agent Service

Status: complete within the scope and accepted limitations below. All deliverables are implemented and tested with 100% line and branch coverage, and CI validates them on Ubuntu, Windows and macOS. The baseline with an API ran every scenario twice with DeepSeek V4.1 Flash through the API of GapGPT and the agent service, and all 18 runs passed. M15 follows M14 and comes before the Desktop Application Track. The desktop application and the browser UI are clients of this service, so neither of them contains the agent, and a browser, which can neither start processes nor reach the files of the machine, is no obstacle.

### Goal

Run the agent as a service that a UI drives over a protocol.

### Deliverables

- [x] Session host
- [x] Service process
- [x] Protocol for commands and events
- [x] Approvals over the protocol
- [x] Access control
- [x] Reconnection
- [x] Settings and keys of the service
- [x] Client library
- [x] Console client
- [x] Documentation

### Expected Result

The agent runs in a process of its own, on the machine that has the repository, the .NET SDK and Git. A client connects to it, opens a workspace, starts a task, follows the events of the run as they happen, answers the approval requests, stops the run and reads its outcome with its usage. The client can be the desktop application, a UI in the browser or a program on the command line. None of them contains the agent, and a client that was closed finds its run again. Only a client that holds the secret of the service can use it.

### Planned scope

1. **Session host**: a layer without a UI and without a network that turns the settings of M12 into sessions. A session has a workspace, runs tasks, publishes its events and asks for approvals. The service is a transport on top of it, and tests use it directly. Until then the evaluation runner of M14 assembles the agent by itself. The session host takes that assembly over, and the runner is moved onto it, so that the agent is assembled in one place.

2. **Service and protocol**: the service offers commands and a stream of events over a documented protocol with a version, which a browser can speak as well. What a command and an event contain belongs to the protocol and not to the internal types of the agent.

3. **Approvals**: an approval request becomes an event that a client answers. What happens to a request that nobody answers is decided before the start.

4. **Access control**: the service changes files and starts commands, so it is a way into the machine. It listens on the local machine only, on a port that is chosen at its start, and every request needs a secret that is created at the start and given to the client that started the service. A request from another origin or under another host name is refused, which keeps a web page that the user visits from calling the service. Access from another machine needs encryption and credentials and is not part of M15.

5. **Reconnection**: a session lives in the service, not in a client. A client that connects again gets the state of the session and the events that it missed, so a long engineering task outlives the UI.

6. **Settings and keys**: the configuration of M12, the keys of the providers and the directories outside the workspace belong to the service. A client changes settings through the protocol and does not keep a key.

7. **Clients**: a .NET client library for the desktop application and the browser UI, and a console client that shows a run live and answers approvals. The console client is the first way to use the agent interactively.

8. **Security model**: the model of M12 gets one more boundary, between a client and the service. The user is whoever holds the secret of the service, and the audit log records which client started a run and answered an approval.

9. **The baseline with an API**: at the end of M15 the scenarios of M14 run live against the service of a provider, which M14 did not measure: the model DeepSeek V4.1 Flash through the API of GapGPT, several times each under a cost limit. The report then holds a rate for every scenario, the usage that the service reports and, with the price of the model, the cost.

10. **Not in scope**: several users, a service that is hosted for others, and access over a network.

### Decisions

Made on 2026-12-16, before the start.

- **Transport**: HTTP with JSON for the commands, and Server-Sent Events for the events of a session; both are part of .NET, and a browser speaks both. A client that connects again names the last event that it saw, as the standard of the events provides. The service listens on the loopback address only. A pipe for the desktop application can follow when it is needed.
- **A request for approval that nobody answers** waits ten minutes, a setting of the service, and then counts as denied. The audit log records that it expired.
- **Clients of a session**: several clients can follow one session. Any client that holds the secret can answer a request for approval; the first answer decides, and the audit log records the client.
- **The secret**: the service creates it at its start and writes one line of JSON with the version of the protocol, its address and the secret to its standard output, for the client that started it. It can write the same to an endpoint file that only its user can read, for a second client.
- **The keys of the providers**: environment variables of the service in M15, and the secure store of the operating system later. The protocol says whether a key is set, and never shows its value.

### Exit Criteria for M15

- [x] A client starts a run, follows its events, answers an approval and reads the outcome through the real service, in tests with a scripted model
- [x] A request without the secret, from another origin or from another machine is refused
- [x] A client that disconnects and connects again follows its run to the end
- [x] The evaluation runner of M14 runs its scenarios through the session host
- [x] A recorded run of M14 replays through the service with the same outcome as without it
- [x] The scenarios of M14 ran live with DeepSeek V4.1 Flash through the API of GapGPT, and the report holds the rate of every scenario and the usage that the service reported
- [x] The protocol is documented and has a version
- [x] Documentation for the people who write a client and who run the service
- [x] Build, tests and coverage gate pass in CI on Ubuntu, Windows and macOS

---

# M16 — Native Tool Calling

Status: complete within the scope and accepted limitations below. All deliverables are implemented and tested with 100% line and branch coverage, and CI validates them on Ubuntu, Windows and macOS. The comparison ran every scenario of M14 twice in each form with DeepSeek V4.1 Flash through the API of GapGPT and the agent service, and twice in the native form with the deployment that GapGPT hosts in Iran. The text protocol stays the default, and the setting `toolCalls` chooses the native form for a model. M16 does not hold up the Desktop Application Track.

### Goal

Call the tools of the agent in the native form of every provider that offers one, and keep the text protocol of today as the fallback.

### Deliverables

- [x] Tool calls in the native form of each provider
- [x] The text protocol as the fallback
- [x] Simulator and recordings for both forms
- [x] Comparison of the two forms
- [x] Documentation

### Expected Result

The agent gives a provider that supports tool calling the definitions of its tools in the form of that provider, and reads the calls of the model as structured calls; every result goes back bound to its call. Where the service, the server or the model offers no tool calling, and where a responder answers through the simulator, the agent speaks the text protocol of today, so the blind rounds and the relay keep working. The loop, the tools, the permissions, the completion check and the review do not change. A comparison on the scenarios of M14 shows what the native form changes, and the default form is chosen by it.

### Planned scope

1. **Requests and answers with tools**: the abstraction of a provider carries the definitions of the tools in a request, structured tool calls with their identifiers in an answer and in a stream, and the result of every call as a message of its own. The text protocol is one way to carry them.
2. **Providers**: the chat completions protocol with `tools` and `tool_calls` for OpenAI, GapGPT and OpenAI-compatible services, the Messages protocol with `tool_use` and `tool_result` for Anthropic, and the generate-content protocol with function declarations and function responses for Google. A local server or a model without tool calling keeps the text protocol.
3. **The choice of the form**: a setting per provider and model: native, text, or native with the text protocol when the service refuses tools. The instructions of the agent describe the form in use: the text protocol keeps its description in the instructions, the native form leaves it out.
4. **Simulator and recordings**: the simulator accepts the definitions and the tool calls of every protocol, so that a responder and a recording can answer a run in the native form. The recordings of the rounds and the regressions of M14 replay with the text protocol, with the outcomes of the reference.
5. **What does not change**: the definitions of the tools are input tokens in either form, so the native form is chosen for calls that can always be read, and not for tokens. Fewer tokens come from giving a run only the tools that it may use, from shorter results of the tools and from the cache of the provider.
6. **Comparison**: the scenarios of M14 run with the model of the baseline of M15, DeepSeek V4.1 Flash through the API of GapGPT, in both forms and several times each, under a cost limit. The report compares the rates, the unreadable calls, the refused answers, the tokens and the cost. The deployment of the model that GapGPT hosts in Iran, `gapgpt/deepseek-v4.1-flash`, runs as well: in the baseline of M15 it answered the text protocol with nothing, because its server takes the calls that the model writes in its native form out of the answer when the request carries no tools, so it can only be measured in the native form.
7. **Not in scope**: tools that a provider runs itself, such as its search or its code interpreter, and a change of the tools of the agent.

### Decisions

The questions were open at the start. The first one was decided on 2026-12-18 by the [comparison](../../evaluation/validation/native-comparison/README.md), the others while the forms were built.

- **The default form** is the text protocol. With DeepSeek V4.1 Flash both forms passed the scenarios: the text protocol 18 of 18 runs, the native form 17 of 18, and the run that did not pass showed a defect of the agent that does not depend on the form, which is fixed. The native form read every call but one, where the text protocol could not read 17 calls in 9 runs; it also needed 19% more model calls, 16% more prompt tokens and 12% more cost for a run that passed, because the model makes fewer calls in one answer in the native form. The setting `toolCalls` chooses the native form for a model, as for the deployment that GapGPT hosts in Iran, which answers in the native form only and passed 17 of 18 runs in it, the other one lost to the connection.
- **A recording keeps the text form**, which the simulator translates for a request that offers tools; a result of a call is a message of the role `tool`. A recording knows the form of its run and replays in it, so the recordings of M14 replay in the text protocol.
- **The calls of one answer run one after the other**, as in the text protocol, because a call can depend on an approval or on the change of an earlier one.
- **No strict schema of a provider**: the agent checks the arguments against the schema of the tool in either form, and a strict schema of OpenAI would need every property to be required.

### Exit Criteria for M16

- [x] Every provider with tool calling sends the tools of the agent in its native form, and the text protocol serves the others
- [x] The scenarios pass with a scripted model in both forms
- [x] The recordings of the rounds of M14 replay with the outcomes of the reference
- [x] The comparison on the scenarios of M14 is recorded, and the default form is chosen by it
- [x] Documentation for the native form, its setting and its limits
- [x] Build, tests and coverage gate pass in CI on Ubuntu, Windows and macOS

---

# M17 — Verified Workflows

Status: complete within the scope and accepted limitations below. All deliverables are implemented and tested with 100% line and branch coverage, and CI validates them on Ubuntu, Windows and macOS. Both experiments were measured with DeepSeek V4.1 Flash through the API of GapGPT: `verify_change` against the agent without it, in five runs of every scenario of M14 in each arm, and the workflow `dotnet.verify-module` against the agent, in five runs of a routine check of two modules. `verify_change` stays a setting that is off by default, and a workflow stays a definition in the code, without an engine for workflows. M17 did not hold up the Desktop Application Track.

### Goal

Do a verified routine step again by its method, under the permissions, the approvals and the evidence of today, and measure what it saves.

### Deliverables

- [x] Verification of a change in one call
- [x] A routine task without a model
- [x] Measurement of both experiments
- [x] Decision on the next step of workflows
- [x] Documentation

### Expected Result

The agent can verify a change in one call, which builds, tests and reviews it with the tools of today, and a routine task of a module can run without a model at all. Each experiment is compared with the agent that does the same work step by step, and the comparison says what each saves, in model calls, tokens, cost and time, and whether it produced a success that was none. Whether a definition of workflows, a catalog and a protocol for them follow is decided by that evidence.

### Planned scope

1. **The rule**: what is used again is the method of the work, never a permission, an answer of a model or the result of an earlier run. A success is proven by the evidence of the run that claims it.
2. **Verification of a change in one call** (`verify_change`): an optional tool, switched off by default, that runs `build_project`, `run_tests` without a filter for the same target, and `review_code`, and stops at the first failure, refusal, cancellation or missing evidence, with the step and its reason. The single tools stay, for a bug that is reproduced and for the tests before the first change.
   - Every step goes through the executor of every tool call: the budget, the permissions, the approvals, the removal of secrets and the audit log. That the composite call is allowed does not allow its steps.
   - A refused step is recorded for the independent reviewer, and every step is reported as an event, so that a client sees what runs.
   - The composite call and its steps are recorded as parent and children, so that the limit of the tool calls and the time of the tools count every step once, in both arms of a comparison.
   - A review that succeeded as a call is not an approval: an incomplete review, or one with an error, fails the verification, read from the review of the session and not from its text. The completion criteria stay the reference for the end of a task; a verified change is not a completed task.
   - The independent reviewer stays where it is required, so this is no path without a model call. A review is not cached in the first round.
   - In the read-only mode the tool is not offered.
3. **A routine task without a model** (`dotnet.verify-module`): a definition in the code, chosen explicitly, maps its input to one allowed project and stops at none or several, and runs the real build and tests in the sandbox. Its success means that the build and the tests passed in the named scope, not that a change is verified, a task completed or a merge allowed. It uses the tools as they are, without settings that they do not take, and runs in the evaluation runner without a provider and without a model call. A catalog that can be changed, if one is needed later, lies outside the workspace and is approved by the hash of its content, and no sensitive input is recorded as it is.
4. **Measurement**:
   - The primary measure of the first experiment is the number of model calls in a round of verification, which was 2.4 in the baseline of M15, counted as the report of the evaluation counts it; the proposal quoted 1.9 from a first count. The cost of a task that succeeded follows it. The run-to-run spread of the baseline, up to 4.5 times the cost between two runs of one scenario, hides an effect of ten percent in the cost of a few runs.
   - Both arms run on one commit, with the same model, protocol, reviewer, budget, permissions and start, several times each, at least five runs of every scenario. The calls of a reply are not counted as model calls.
   - The recordings of M14 replay as the regression; the use of the new tool needs live runs.
   - The calls of the model and of the reviewer, the time, the time of a person, the cost of a task that succeeded and every success that was none are reported apart, and the second experiment is reported apart from the first.
   - The savings that were estimated from the baseline are hypotheses, not criteria.
5. **Failures that must not end as a success**: a build that fails, a test that fails or no test at all, a filtered test run, an ambiguous target, a step that the permissions refuse in the middle, a cancellation, an incomplete review or one with an error, and a change after the review.
6. **Not in scope**: workflows extracted from a recorded run, a workflow chosen by matching a task, planning again and handing over to a model on its own, a kind of task for workflows in the protocol of the service and `pr.collect-evidence`, which reuses `PullRequestComposer` and follows only after the first measurement, and workflows of the metadata of MTPR, which belong to M9.

### Decisions

Made on 2026-12-18, before the start.

- **The runs and the budget**: five runs of every scenario of M14 in each arm, with the model of the baseline of M15, DeepSeek V4.1 Flash through the API of GapGPT, in the text protocol and through the agent service, under a limit of 0.25 USD for every run. The second experiment runs its scenario five times with the agent and five times with its workflow.
- **The switch** of `verify_change` is the setting `verifyChange` of the configuration, so that a run and its service choose it, and `MTPR_AGENT_VERIFYCHANGE` replaces it. It is off by default.
- **A composite call runs its steps through the runner** of the agent and not inside the executor, so that every step is reported as an event and recorded for the reviewer when it is refused, as a call of the model is.
- **The second experiment has a scenario of its own**, `verify-modules`, with a module whose tests pass and a module with a test that fails, and the workflow arm runs in the evaluation runner with `run --workflow`.

Made on 2026-12-19, by the [comparisons](../../evaluation/validation/verify-change-comparison/README.md), which cost 1.80 USD.

- **`verify_change` stays, as a setting that is off by default.** A round of verification took 1.01 model calls of the agent with it and 2.56 without it, in every scenario that verifies a change. A run took 21% fewer model calls and 28% fewer prompt tokens, and a task that succeeded cost 0.0178 USD in place of 0.0217 USD, which lies within the spread of the runs. 43 of 45 runs passed with the tool and 44 of 45 without it; the three that did not got an empty answer of the service, and no run of either arm ended as a success that was none. The time of a run did not change. The default follows after the same comparison with a second model or in the native form: one model is the evidence of today, and a default changes the instructions of every coding run.
- **No engine for workflows.** The workflow did the routine of two modules in five of five runs without a model call, at no cost, in 2.2 minutes; the agent did it in five of five runs with 6.6 model calls, for 0.0071 USD, in 3.8 minutes. The saving is real, and it is that of one routine that a host has to choose by its name, where the first experiment saved model calls inside every task that changes code. So no definition format, no catalog that can be changed, no workflow extracted from a recorded run and no matching of a task follow. A workflow stays a definition in the code that a host chooses by its name, and the next one is added only with a comparison like this one.
- **The next steps**, in this order: the comparison of `verify_change` with a second model, which decides its default; a kind of task for workflows in the protocol of the service together with the Desktop Application Track, when a check that needs no key is a capability of its own there; and `pr.collect-evidence` only when a measurement shows the model calls that it would save. What a workflow is for is certainty and not the money: it needs no key, cannot get an empty answer, and reports in the same way every time.

### Accepted limitations

- The comparisons measured one model in the text protocol, and five runs of a scenario do not establish an effect on the cost.
- A run whose service answers with nothing fails at once, in either arm; three of the 90 runs of the first experiment did.
- A workflow runs in the session host of a process. The agent service and the console client do not offer it.

### Exit Criteria for M17

- [x] `verify_change` verifies a change under the permissions, the approvals, the budget and the audit log of every tool, and no scenario of failure ends as a success
- [x] `dotnet.verify-module` reports a real success and a real failure of two modules without a provider and without a model call
- [x] The comparison of each experiment with the agent that works step by step is recorded, with the measures above
- [x] The decision on the next step of workflows is recorded with its evidence
- [x] Documentation of both experiments, their switches and their limits
- [x] Build, tests and coverage gate pass in CI on Ubuntu, Windows and macOS

---

# Desktop Application Track

Starts after M15. The desktop application is a client of the agent service: it starts the service on the machine of the user, connects to it and shows what the service reports. Each step should give the user a usable desktop capability.

The first step already runs the agent. A shell that cannot run a task would leave the first use of the agent to the second step, so the connection to the agent loop, the live display and the approval prompts moved from D2 to D1, in their simplest form. D2 turns a run into a conversation, D3 keeps the conversations in projects and adds the tasks that are more than a conversation, and D4 brings the same UI into the browser.

### D1 — Desktop Shell and Live Run

Status: complete within the scope and accepted limitations below. All deliverables are implemented and tested: the view models with 100% line and branch coverage, and the window on the headless platform, with the agent service in a process of its own and the provider simulator in place of the provider. CI validates them on Ubuntu, Windows and macOS. No model was called for D1; the live runs of M14 and M15 stand for the agent.

- [x] Avalonia application running on Windows, macOS, and Linux
- [x] The application starts the agent service of M15, connects to it, and stops it when it closes
- [x] Open a repository folder
- [x] Settings screen (provider, API key, model, address of a local server) with a connection test
- [x] Run view: a task is entered, started and stopped
- [x] Live display of model calls, tool calls, permission decisions and retries
- [x] Approval prompts for file writes and commands
- [x] Outcome of a run with its usage and its cost
- [x] The application works with the provider simulator of M13: with a responder, or with a recorded run that needs no model
- [x] Documentation

#### Decisions

Made on 2026-12-20, the first five before the start and the others during the implementation.

- **Avalonia 12.2 and CommunityToolkit.Mvvm 8.4**, both under the MIT license. Avalonia collects anonymous usage data at build time unless `AVALONIA_TELEMETRY_OPTOUT=1` is set; the building guide describes it.
- **Two projects for the application**: `MTPR.Agent.Presentation` holds the view models and is covered completely, and `MTPR.Agent.Desktop` holds the views, which decide nothing, and is left out of the coverage explicitly.
- **The workflows run on the branches of the track**, whose names start with `D`.
- **The application ships together with the service**, which lies in a directory of its own next to it and runs in a process of its own. The application contains no agent.
- **A running service is used, and otherwise the application starts one.** A service of the user that runs already is used and left running. Applications take turns when they look for a service, and a service holds its data directory while it works, so that two programs never work on the settings and the sessions of a user with two services. A service that the application started stops with it, also when the application is ended from outside.
- **Before the application stops its service, it asks the service what works there.** Other clients can use the service that an application started, so the question names the runs of every client and not only the run that the window shows. This holds when the application closes and when it connects again because its service does not answer. The user agrees to the runs that a question named, each known by its service, its session and its number, and is asked again about every other one.
- **The agent counts, and the clients show its counts.** Every event of a run carries them, so the live display says what the report of the run says at its end.
- **The provider is chosen through the protocol and kept by the service**: its name, its address and the name of the variable that holds its key. The options of a start count before the choice. The application stores no setting, so the console client and a later UI in the browser see the same ones.
- **A key that the user enters is held in the memory of the service** until it stops, and is written nowhere. The agent keeps it out of what it sends to the model and out of what it records, as the value of a variable. The secure store of the operating system is a later step.
- **The connection test is a command of the service**, which alone has the key: one short request to the model of the settings.
- **The three commands are additions within version 1 of the protocol.**

#### Scope and accepted limitations

1. **What the application runs**: coding tasks. Follow-up messages and the rich display of changes and of the output of builds and tests are D2, engineering tasks and the history of the sessions are D3.
2. **The key**: a key that is entered in the application is entered again after the service was started again. A variable of the service that holds the key is read at every start.
3. **Permissions and limits** are settings of M12 that the window does not show. They are set in a configuration file or with the console client, and the window keeps them.
4. **Sessions**: a session in a service that goes on after the application stays open until a client closes it. A service that the application started ends with the application: the runs of other clients are asked about before, and their sessions without a run are closed without a question. A run that another client starts in the moment between the last answer of the service and its stop is not asked about. An application that is ended from outside asks nobody. Whoever wants a service that outlives the window starts it himself.
5. **Displays**: the window was opened on a real display on Windows. On macOS and Linux the same views, bindings and code run on the headless platform in CI, without their window systems.
6. **A recorded run and the connection test**: a simulator that replays a recording gives the test of the connection the next recorded answer, so a recorded run is started without a test before it.
7. **Packaging**: the application runs from the output of a build or of `dotnet publish`. Installers and signing are not part of D1.

### D2 — Agent Chat UI

Status: complete within the scope and accepted limitations below. All deliverables are implemented and tested: the conversation, the service and the view models with 100% line and branch coverage, and the window on the headless platform, with the agent service in a process of its own and the provider simulator in place of the provider. CI validates them on Ubuntu, Windows and macOS. One [live round](../../evaluation/validation/conversations/README.md) recorded conversations with a model, and every later check replays them.

- [x] Chat view: a session is a conversation, and a follow-up message continues it, with support in the agent loop
- [x] Rich display of tool calls and results: changes as differences, and the output of builds and tests
- [x] Approvals that show the difference they approve
- [x] Permission mode and limits of a session, with a manual and an automatic way to approve
- [x] Recorded live runs, so that a conversation replays without a model
- [x] Documentation

#### Decisions

Made on 2026-12-25, the first six before the start and the others during the implementation. The last fifteen were made after the reviews, two on 2026-12-26, one on 2026-12-27, two on 2026-12-28, four on 2026-12-29, one on 2026-12-30, two on 2026-12-31 and the last three on 2027-01-01.

- **What the model remembers**: the messages of the user, the answers of the agent and the last message with all its steps stay in full, and the results of the tools of the messages before are shortened. A conversation has a limit of 100,000 characters unless the settings name another one. After a change of the provider, of the model or of the form of the tool calls the conversation goes on with a digest of what was said, because another model cannot be given the steps of the former one.
- **How a message ends**: a message that changed no file ends with its answer, and the UI says that nothing was changed. A message that changed files is complete after the build, the tests and the review, as a coding task is.
- **What an approval approves**: a request that asks for a change shows the difference, and a yes holds for exactly this content. A file that changed while the request waited is not written. The model is told which files the user changed between two messages.
- **Two ways to approve**: *manual* asks before every change and every command, as before, and *automatic* lets the agent do what is safe and asks for what is risky, such as deleting a file or running a command of its own choice.
- **Live runs are recorded** by the evaluation runner. One live round of conversations is recorded under a limit of 1 USD, and every later check replays it.
- **No new packages**: the differences and the simple formatting of an answer are views of the application. Syntax highlighting follows at the end of D3.
- **The conversation is a part of the agent, and the service keeps it.** A client shows it and never sends it back, so the console client and a later UI in the browser have the same conversation.
- **Automatic is a list of what runs without a question**: writing and editing files, builds, tests and the evaluation of a project. A tool that is added later asks until somebody decides about it. In no mode does a file tool write below `.git`.
- **The permission mode and the limits belong to a session**, hold for the answer to one message, and end with the session. Every project gets its own in D3.
- **The answer has the language of the message.** The instructions asked for the language of the user at first, and in the live round the model answered English messages in Chinese. They name the message now, and a scenario checks it with a message in English and one in Persian.
- **Messages, reports of tool calls, settings of a session, changes of single settings, the key of a provider alone and the revision of a key are additions within version 1 of the protocol.**
- **What the user chose before a message holds for that message.** The application sends a message when the service has every change of the settings before it, and keeps the message back when the service did not take one, or did not confirm it. A run never starts with a permission that the user took back before.
- **A client changes single settings, and the service puts the changes of all clients together**, so that no client undoes what another one changed at the same moment.
- **The service decides which paths are one folder**, and asks the file system for it. A conversation, a permission mode and limits belong to a folder and not to the text of its path, so no client compares paths: it asks the service for the session of a folder. Two folders whose paths differ only in the case of a letter have a session each where the file system tells them apart.
- **The service decides whether a session is still needed.** The clients share the session of a folder, and none of them knows what the others do at this moment. An application that leaves a folder says only that, and the service closes the session when nobody used it, in one step, so that no run of another client starts in between and is lost. A permission mode and limits of the session count as a use as well, because they end with it. A user who closes a session by its name still ends the run that works in it.
- **A client sends only what its user changed.** What a window read before can be old, so sending it back undoes what another client chose meanwhile, also when the service puts the changes together. The provider and its address are one choice and are sent together. A key names the provider that it is for and has a command of its own, so entering a key decides about neither of them. There are no versions of the settings: when two clients change the same one, the last change counts.
- **A client learns that a key is another one, and nothing about the key itself.** What the test of a connection found counts for the key that was tested, and a client sees of a key only that the service has one. So the service gives every key a revision, chosen at random, because whatever comes from a key could be compared with a guess. A client only compares it, and takes the finding away when the service does not name one.
- **The window shows the folder that the user chose last.** The service can find a folder late, and its answers come in any order. A run that starts meanwhile keeps the user in its folder, because the window of another folder would show neither what the run does nor what it asks.
- **A provider keeps the key of its request out of what its service says about a failure.** A service can repeat the key that it refuses, and its words become the outcome of a run, which is shown, stored and told to the model that goes on with the conversation. Only the provider knows for certain which key a request carried: the agent service can have another one by the time the answer comes, and a host can name no secrets at all.
- **The settings wait for the service, and take nothing that would be lost.** The answer to a saving replaces what the form shows. Joining it with what the user wrote meanwhile would have to decide for every field what the change means then, such as a key whose provider the answer replaces. The service usually answers within a moment, so the form waits for it and stays open until then, and the user sees what was refused. It does not wait for a model that answers a test. What was not saved outlives a lost connection, and goes when the user closes the settings.
- **Saving the settings is no transaction, and the window says how far it came.** The provider with its key and the model with its prices are two requests, because the service keeps them apart, so a saving can end between the two. The window names what the service confirmed, what it did not take, and what nobody knows because the answer did not come. The next saving sends only the rest. Nothing is taken back, because another client can have made a choice meanwhile, and taking back can fail as well. When only the reading after a saving fails, the settings are saved.
- **What works now is what the service says now, and the events tell what was before.** The events of a session begin with its first run, and in a long conversation it takes a while to read them. So a client takes the run that works and the requests that wait from the description of the session, and the window offers from the first moment on what fits to them. The events of earlier runs only build the conversation: none of them makes a run work again or ends the one that works, and nobody is asked about a request that was decided before he came. The description is right by itself, also while runs start and end.
- **The file system decides which paths are one target or one file, and one rule asks it.** What proves a task names projects and files by their paths, and the model, MSBuild, Git and the reports of the coverage each write them in their own way. Comparing the texts asked for tests that had been run, and comparing them without case let the tests of one project stand for those of another one. So the tools record the place that they worked on, and everything that compares paths asks the same rule. Where nobody can say whether two paths are one, they are two: a test run that is repeated costs less than a success that was none.
- **A test is known by more than its name.** A bug is fixed when the test that failed passes, and the name that a test runner shows does not say which test that is: xUnit cuts long arguments off, two methods can have one display name, and other frameworks leave out the class. So the tools record the assembly, the method and the case of a test beside its name, and only the success of the same case counts. Where the report does not tell two tests apart, neither of them proves anything, and the agent is asked to reproduce the bug once more. The names stay for people and for the model to read.
- **The order of the runs proves a fix.** A test fails, the task changes the content of a file, and the same test passes in a run of every test that no failure follows. A success from before the failure proves nothing, also when a filtered run found the failure and so did not replace the run of every test. A test that fails and then passes with the same code was not fixed either: otherwise an agent could run every test once more until it passes. A filtered run that passes takes nothing back. The record of a task and its checkpoint have always kept the runs in their order, so neither of them changed.
- **The content of the files says what changed.** A tool that succeeds did what it was asked for, and that can be what the file contained already. A tool that fails can have written a part of it. So the files are compared before and after a call, and for the evidence also over all calls since a test run, because a change that was taken back leaves the same code. A content that nobody can read counts as changed: a result that is established again costs less than one that describes other code. Nobody is asked about a call that would change nothing, because whoever is asked about nothing learns to say yes without reading.

#### Scope and accepted limitations

1. **The history**: a conversation lives as long as its session in the service. It is lost when the service stops, until D3 keeps it on disk.
2. **Knowledge**: the sessions of the application have no documentation and no memory of the workspace, as in D1; the console client can open a session with them. A project of D3 could name both. The context that a coding task retrieves for its start is retrieved for the first message only, and a later one finds what it needs with the tools.
3. **What a review sees**: everything that is not committed, also what the user changed and what earlier messages changed. What an earlier message verified is not tested again when the tests of a later message are those of another project.
4. **Changes of the user during a run** are not told to the model; those between two messages are. A file that the user changes while its approval waits is not overwritten, and counts as changed by the task.
5. **A run that ended early** leaves its changes. The next message is told that nobody verified them, and it can still end with its answer when it changes nothing itself.
6. **The automatic mode** trusts the code whose build and tests it runs, also the code that the agent wrote just before, and overwrites the text of files also when they were never committed. The chat shows every difference.
7. **Limits** hold for one message and not for a conversation, whose cost the window shows.
8. **The chat** selects text within one paragraph of an answer and copies the whole one, and shows code in one colour until the end of D3.
9. **The live round** is one round with one model. How well another model works with a conversation is not known.
10. **What another client changes** in the settings, the approval or the limits appears in the window when it reads them again: when the settings or the limits are opened, after a change in the window, after connecting again, and when the folder is opened again. A message works with what the service has. When two clients change the same setting, the last change counts; the provider and its address are one setting, and so are the two prices of a model.
11. **A folder with two mounts**, such as a drive letter for a directory of the network, counts as two folders with a session each, and so does a folder to which a link on a share of Windows leads outside of the share. It is opened by one path.
12. **What is not saved**: what the user changed in the settings goes when he closes them, without a question. Limits that he wrote and did not apply go when he opens another folder and when the connection is lost.
13. **A saving in two steps**: a saving that changes the provider and the model can end with the provider saved and the model not. A run that starts then works with the new provider and the model of before, until the user saves the rest. The window says which part is saved.
14. **Two names for one target**: in a directory that nobody may list, two ways to write a target that differ in the case of a letter count as two targets, also where the file system finds one file by both. The agent is then asked to test once more.
15. **A file that was renamed only in case** is found in Git by the name that Git has, and not by the one on the disk.
16. **A row of a theory** is another test after the workspace was moved or is opened by another path, after the project got another output directory, and after the class got another test collection, because xUnit computes the identifier of a row from them. In a workspace that is opened through a link on Linux or macOS, it is also another test in a run without a target than in one with a target. A row that is found while the theory runs is known by its name alone, and not at all when the name is cut off. The agent is then asked to reproduce the bug once more.
17. **A change between a failure and a success** is seen, and not what it is for. The content of the files is compared and not its meaning, so a comment is a change as well. Whether it is the fix of the recorded cause is a question for the review. Only a bug fix and a regression fix ask for the order of the runs: in a task of another kind a filtered run that fails after every test had passed does not stop the completion, and the description of the pull request names what failed.
18. **A version in a property** is found by reading the files and not by evaluating them. It is changed at every place that sets the property, whatever the condition of the place. A version that only contains a property, such as `$(Major).0.1`, is left alone, and the agent is told how to change it.

### D3 — History And Tasks

Starts after D2 is merged.

- [ ] Projects: the application works in projects, and a chat belongs to a project
- [ ] Import and export of a project with all its chats
- [ ] Session history: the chats of a project, including the sessions that are still running in the service, open again and go on
- [ ] Engineering tasks: started by their kind and continued from a checkpoint
- [ ] Check of a module without a model
- [ ] Syntax highlighting of code and differences
- [ ] Documentation

#### Decisions

Made on 2026-12-25, together with those of D2.

- **The history is kept on disk** by the service, without keys, for 30 days and up to 200 MB by default. Every project can change both, and its history can be deleted and switched off.
- **Every project has its own permission mode and its own limits**, with which its chats start. In D2 they are set for one session at a time.
- **A chat that goes on after the service was started again** starts with the digest of D2.
- **The check without a model** is the workflow `dotnet.verify-module` of M17, as a kind of task in the protocol of the service.
- **Syntax highlighting comes last**, because it needs new packages.

### D4 — WebAssembly Target *(scope to confirm)*

- [ ] Run the Avalonia UI in the browser via WebAssembly, as a client of the agent service

The agent runs in the service, on a machine that has the repository, the .NET SDK and Git; the browser is only the screen. The service can serve the browser UI itself, which keeps both under one address. A service that is hosted for several users is another product and not part of D4.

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
