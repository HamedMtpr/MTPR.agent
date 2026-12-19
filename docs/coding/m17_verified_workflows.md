# M17 — Verified Workflows: Coding

- [Back to index](index.md)

## Scope

M17 tests whether a routine part of the work can be done again by its method, without asking the model for every step, under the permissions, the approvals and the evidence of today. It adds two experiments, and neither runs unless it is chosen: `verify_change`, which verifies a change in one call of the agent, and the workflow `dotnet.verify-module`, which builds and tests one module without a model. What is used again is the method of the work, never a permission, an answer of a model or the result of an earlier run, and a success is proven by the evidence of the run that claims it.

This guide describes how the code is built up and why. How the experiments are switched on and measured is described in the [operations guide](../operations/m17_verified_workflows.md), and what the tests establish in the [testing guide](../testing/m17_verified_workflows.md).

## Composite tools

A composite tool is a tool whose call runs other tools, one after the other. `ICompositeTool` is an `ITool` with the names of its steps, `StepNames`.

- **Dispatch through the runner.** `AgentRunner` gives the call of a composite tool a dispatcher of its steps, `ToolCall.Steps`, which runs a step as the runner runs every call of its model: it reports the step as `ToolStarted` and `ToolCompleted`, sends it through the executor, and records it for the independent reviewer when it is refused. Every step therefore passes the budget, the permissions, the approvals, the removal of secrets and the audit log of a single call. That the composite call is allowed does not allow its steps.
- **Parent and children.** A step has the identifier `<call>.<position>`, such as `call-3-1.2`, and names the composite call in `ToolCall.ParentId`. The audit log writes `parent` for a step and `composite: true` for the composite call, which it writes after its steps.
- **Counted once.** `GovernedToolExecutor` tells `RunMonitor` whether a call is the call of a composite tool. The monitor records such a call in the audit log but not in the budget or in the measures: its steps count by themselves, so the limit of the tool calls and the time of the tools count every step once. `AgentExecutionState.ToolCallCount` counts the steps as well and not the composite call. The limit is checked before the composite call too, so a run that used its limit cannot start one.
- **One level.** `ToolRegistry` refuses a composite tool whose step is not a registered tool or is itself composite, and the dispatcher of a call runs the steps that the tool declares and no other call. It refuses a call of anything else with an `InvalidOperationException`, which the executor turns into a failed composite call with the reason, and that call runs nothing. So a step is never a composite call, when the tools are registered and when they run. One level keeps the parent and its children apart in the audit log.
- **What reaches the model.** The composite call returns one result, which the model reads as the result of its call; the steps are not separate results in the conversation.

## `verify_change`

`VerifyChangeTool` runs `build_project` and `run_tests` with the same optional `target`, and then `review_code`. The test run has no filter, and the review reviews the changes whatever the target.

- **Stop.** The verification stops at the first step that fails, that is refused or that leaves no evidence, and says which step and why: `Not verified: <reason> Fix the cause, and verify again.`, followed by the result of every step that ran. A step that was refused fails the composite call; it is not a refusal of the composite call itself, which was allowed. A cancellation of a step ends the call, and the runner ends the run as cancelled.
- **Evidence and not text.** A step that succeeded as a call verified nothing until the session shows it: a successful build of the target (`CodingSession.Build` and `BuildTarget`), a test run of every test of the same target that passed and ran at least one test (`Tests`, `TestCount` and `TestTarget`), and a review whose report is complete and found no error (`CodingSession.Review`). A review that ran is a report, not an approval: an incomplete review, or one with an error, fails the verification. Warnings and information do not.
- **After the review.** The steps run one after the other, so the evidence of an earlier step can be gone by the end, for instance when the review step changed the workspace. The evidence of every step is checked again after the review, and a verification without it fails with `After the review: …`.
- **No completion.** A verified change is not a completed task. The result says so, and the completion criteria stay the reference for the end of a task: a change after the verification discards what it proved, and the task needs another verification.
- **The reviewer stays.** The review step calls the independent reviewer where it is required, so this is no path without a model call. A review is not cached: a diff that did not change does not show that the requirements, the evidence of the tests, the coverage, the searches in the documentation or the decisions of the permissions did not.
- **Access.** `ToolAccessCatalog` classifies `verify_change` as a call that changes the state of the task: it runs no command and changes nothing by itself. Its `target` is the subject of a rule with a path, as it is for `build_project`. Its steps are decided as calls of their own.

### The switch

`AgentOptions.VerifyChange` is `false` by default. The configuration of M12 sets it with the setting `verifyChange`, a truth value, and an environment variable sets it with `MTPR_AGENT_VERIFYCHANGE=true`: `ConfigurationSchema.TryFindSetting` now accepts a setting of the type `boolean`, and `AgentConfigurationLoader` parses `true` and `false` in any case.

`AgentRunnerFactory` offers the tool only when the switch is on and the permissions are not read-only (`Parts.VerifiesChanges`), because an agent that only reads has no change to verify. `AgentToolRegistryFactory.CreateForCoding` then adds it after `review_code`. The single tools stay, for a bug that is reproduced and for the tests before the first change. `CodingSystemPromptBuilder` gives such a run the verifying workflow, in which step 4 verifies the change with `verify_change` and step 5 fixes and verifies again, and `EngineeringContextBuilder` names the target of an engineering task as the target of `verify_change` too. A run in the read-only mode keeps the read-only workflow.

## The workflow `dotnet.verify-module`

A workflow is a routine that a host chooses by its name and that runs without a model. `WorkflowNames` holds the names; the first and only one is `dotnet.verify-module`.

- **The mapping.** `VerifyModuleWorkflow` maps its input, the name of a module, to the one test project of the module: a test project whose name is the name of the module, or the name of the module followed by `.Tests`, whatever the case. It finds the projects with `RepositoryScanner` and `ProjectParser`, so a library with the name of the module is not its test project. With none or several it stops before any command and names what it found.
- **The work.** It runs `build_project` and `run_tests` on that project as calls `step-1` and `step-2`, through the executor of every tool call, so the permissions, the approvals, the limits, the sandbox and the audit log decide as they do for the agent. It reports every step as an event. The tools are used as they are: the test run of a workflow collects no coverage, because a workflow reviews nothing, and no setting is promised that a tool does not take.
- **The outcome.** It succeeds when the build and every test of the project passed, and its summary says that this verifies no change, completes no task and allows no merge. A step that fails or is refused fails the workflow with the step, the project and the output of the step.
- **The runner.** `WorkflowRunner` checks the name and the input, logs `RunStarted` and `RunCompleted`, and always ends with an outcome: a cancellation ends as cancelled, a limit as stopped by a limit with `LimitReached`, and an unexpected error as failed. With production options it reports what the workflow used, as a run of the agent does: no model call and no token.
- **The factory.** `WorkflowRunnerFactory.Create` assembles the tools with the supervision of the production options of M12, with their own `CodingSession`, so a workflow shares nothing with a run of the agent.
- **The host.** `SessionTask.Workflow(name, input)` is a task of the new kind `SessionTaskKind.Workflow`, whose identifier is the name of the workflow and whose text is its input. `Session.Start` takes no model for it and needs no checkpoints; it refuses a task of the agent without a model. `AgentAssembly.CreateWorkflowRunner` assembles it with the sandbox, the permissions, the limits and the audit log of the configuration. The protocol of the agent service does not offer the kind: by the decision of M17 it follows with the Desktop Application Track.

## The measurement

- **The audit facts.** `ToolCallRecord` holds the identifier of a call, the run that recorded it, its parent, whether it is a composite call, and whether its arguments name a filter. `AuditFacts` reads them from the entries `tool.called`; a log of an earlier version records no identifier, and what it does not record stays empty.
- **The calls of a run.** `RunUsage.ToolCalls`, and the failed and the refused calls, count a composite call with its steps and not by itself, so that both arms of a comparison count every build, test run and review once. A composite call that ran no step, because it was refused, counts by itself. The table of the tools lists `verify_change` with its calls.
- **The rounds of verification.** `VerificationCounter` counts the rounds and the model calls that they took. A round builds, runs every test and reviews one state of the code, with the single tools or in one call of `verify_change`, and ends with its review. It starts with the first of these calls after a change; a change before the review ends it without one, and that round does not count. A filtered test run is no part of a round. The model calls of a round are the model calls of the agent in which its calls were made, which the identifiers of the calls name: `call-3-2`, and `call-3-2.1` for a step. A call of the host, such as the test run before an engineering task, and a step of a workflow belong to no model call. `RunUsage` holds `VerificationRounds` and `VerificationModelCalls`.
- **The report.** It shows the false successes of every scenario, runs that ended as succeeded and did not pass their checks; the cost of a run that passed, when the cost of every run is known, with the cost of the runs that did not pass included; and a section of the rounds of verification of every run, with the calls of `verify_change` and the model calls in a round.
- **The workflow arm.** A scenario can name a workflow with its runs, each with its input and the end that the repository demands: `succeeded` or `failed`. `run --workflow` runs the workflows of the scenarios in place of the agent, in a session of the session host of this process, without a provider, the simulator or a key: `WorkflowSource` is the source of no answers, and `ModelDescription.OfWorkflow` says so in the result. The runs of a workflow follow each other in one workspace. `WorkflowChecks` decides in place of the completion: every run ended as expected, and the audit log records no model call. The outcome of the scenario takes the end of the first run that ended otherwise than expected, so a success where a failure was expected stays a success, which the report counts as a success that was none; its summary holds the summaries of all runs, so the checks of the answer of the scenario apply to both arms.
- **The scenario.** `verify-modules` asks the agent, in the read-only mode with build and test allowed, to build and test the modules `Billing` and `Stock` one at a time and to name every test that fails. `Billing` passes, and one test of `Stock` fails. Its workflow runs `dotnet.verify-module` for `Billing`, which must succeed, and for `Stock`, which must fail.

## Design decisions

- **Through the runner, not inside the executor.** A step that the executor ran by itself would be invisible to a client and unknown to the reviewer when it is refused. The runner reports a step and records its refusal exactly as it does for a call of the model.
- **The evidence of the session decides.** The text of a step is written for a model; what the session recorded is what the completion criteria read as well.
- **The composite call is recorded but not counted.** Counted, it would count its steps twice in the limit and in the time of the tools.
- **A workflow in the code.** A definition in the code is chosen by its name, and its input is mapped to one project; a catalog that can be changed would need an approval by the hash of its content outside the workspace, and is not needed for the first measurement.
- **The workflow arm runs in the evaluation runner only.** The [comparisons](../../evaluation/validation/verify-change-comparison/README.md) decided what follows: no engine for workflows, a kind of task for them in the protocol of the service with the Desktop Application Track, and `pr.collect-evidence` only when a measurement shows what it would save.

## Limitations

- `verify_change` verifies the build, the tests and the review of one target; a change that the target does not cover is caught by the completion criteria, not by the verification.
- The steps of `verify_change` run one after the other, as every call of the agent does, so the verification takes as long as the single tools.
- `dotnet.verify-module` knows the name of a test project and nothing else: a module whose tests lie in a project of another name is not found, and the workflow says so.
- A workflow runs in the session host of a process; the agent service does not offer it yet.
