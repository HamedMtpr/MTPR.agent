# M17 — Verified Workflows: Testing

- [Back to index](index.md)

## Scope

The tests establish that `verify_change` verifies a change under the permissions, the approvals, the budget and the audit log of every single tool, that no scenario of failure ends as a success, that `dotnet.verify-module` reports a real success and a real failure without a model, and that the evaluation measures both experiments. No test needs a key or a network beyond the local machine. How to run the tests is described in the [testing index](index.md).

## Composite calls

- The runner runs the steps of a composite call as calls of their own, in the text protocol and in the native form: every step is reported in the iteration of the composite call between its start and its end, has the identifier `<call>.<position>` and names its parent, and only the composite call gets the dispatcher of its steps.
- A step that the permissions refuse is recorded for the reviewer, the composite call fails, and the model reads which step was refused. The composite call itself is not recorded as refused.
- A step that is cancelled ends the run as cancelled, and the composite call does not complete.
- After a call that ended normally although the run was cancelled while it ran, no further call starts and none is reported: neither the next call of the same answer nor the next step of a composite call.
- Through the executor of production, every step is decided by the permissions on its own: a rule refuses a step of a composite call that was allowed. The audit log writes the parent of every step and marks the composite call; the limit of the tool calls, the time of the tools and the measures count the steps alone, and a run whose steps used the limit cannot make another call.
- The registry refuses a composite tool whose step is not registered or is itself composite.
- A composite call that dispatches a call that is no step of its tool, another registered tool or the composite tool itself, fails with the reason. That call runs nothing and is reported by no event, and the steps before it ran.

## `verify_change`

- It builds and tests the target and reviews the changes, in this order, as calls of their own with the identifiers `<call>.1` to `<call>.3`; the build and the test run get the target, and the review gets none. Without a target it verifies the workspace.
- It stops at the first step that fails or is refused, with the step and its reason, and runs nothing after it: a build that fails, a test that fails, a review that fails, and a refusal of each of them.
- It fails without evidence of the session: a build that succeeded without evidence or with the evidence of another target, a test run without a test, one that did not pass, one of another target, a review without a report, an incomplete review, and a review with an error. Warnings and information do not fail it.
- The evidence belongs to the target however the call writes it, and in another case exactly where the file system finds the project by it. The evidence of another project whose path differs only in case is refused where the file system keeps both, and without a known workspace. The steps get the target as the call wrote it.
- It fails when the evidence of an earlier step is gone after the review, and it lets a cancellation of a step end the call.
- A run that is cancelled during a step that ends normally ends the call as cancelled, after each of the three steps: no further step runs, and after a review that succeeded the verification is no success. Through the runner, every step is reported as completed, the call of `verify_change` does not complete, and the run ends as cancelled without another model call.
- It fails with a message to use the single tools when no runner dispatched its steps.
- With the tools of the agent, a target that the build cannot tell is not verified: a directory in place of a solution or a project, which the build refuses before any command, and a workspace with several solutions and no target, which `dotnet build` refuses. Nothing runs after the build.
- With the real SDK, Git and the configuration of a host, an agent verifies its change in one call, a change after the verification makes `complete_task` refuse the task until the agent verifies again, and the task then completes. The audit log verifies with the key of the host and holds the steps with their parent and the composite call; the report of the run counts eleven tool calls, without the two composite calls.
- A filtered test run is never a step: the test run of the verification carries no filter.

## The switch

- The setting `verifyChange` is off by default, is read from a file and from `MTPR_AGENT_VERIFYCHANGE`, a later source replaces it, and a value that is no truth value is refused with the place where it was found.
- The registry offers `verify_change` after `review_code`, beside the single tools, only when the switch is on.
- An agent in the default and in the autonomous mode is offered the tool and the verifying workflow when the switch is on; an agent in the read-only mode is offered neither. An engineering task gets the tool, the verifying workflow and its target as the target of `verify_change`.
- The coding workflow with the switch verifies the change with `verify_change` before `complete_task` and keeps the single tools for reproducing a bug; the read-only workflow does not change.

## The workflow

- `dotnet.verify-module` builds and tests the one test project of a module, found by its name or by its name followed by `.Tests`, whatever the case, and a library with the name of the module is not its test project. Its summary says what it verified and that it verifies no change, completes no task and allows no merge.
- A module without a test project, or with several, stops the workflow before any command.
- A build that fails, a test that fails, a test run without a test, and a build that the user refuses fail the workflow with the step and the project.
- Under the production options of a host, the permissions decide every step: a rule allowed the build and the read-only mode refused the tests. The audit log holds the steps and no model call, and the report counts two tool calls and no model call, at no cost.
- A limit of the tool calls ends the workflow as stopped by a limit, and an unexpected error, such as a project file that cannot be read, as failed, each with an outcome.
- A workflow that is stopped during a step that ends normally ends as cancelled: after the build without a test run, and after the test run, whose success would otherwise be the success of the workflow.
- A workflow that does not exist and an empty input are refused.
- The session host runs a workflow without a model in a session that keeps no checkpoints, and records it in the audit log as a workflow, by its name; it refuses a task of the agent without a model.

## The evaluation

- The audit facts read the identifier of a call, its run, its parent, the mark of a composite call and a filter of its arguments, and leave empty what a log of an earlier version does not record.
- The rounds of verification count the model calls of a round of the single tools and of `verify_change`, start again after a change, leave out a change that was refused or failed, a filtered test run, the calls of the host and a round without a review, and start every run of a continued task without a round.
- A review that did not follow a build and a run of every test is no round: after a test run alone, after a build alone, after a build and a filtered test run, by itself, repeated, and after a change. The round that builds, tests and reviews after it counts with its own model calls. A round whose latest build or test run did not pass does not count, and a build that failed and passed when it was tried again is a part of its round. A call that was refused is no part of a round, and a round goes on after a review that failed. A `verify_change` that stopped before its review is counted in the round of the next one.
- The usage counts the steps of a composite call and the composite call only when it ran no step.
- The report shows the false successes, the cost of a run that passed when the cost of every run is known, and the rounds of verification with the calls of `verify_change`.
- A scenario names its workflow with its runs; a workflow that does not exist, a workflow without a run, a run without an input, and a run that is expected to end otherwise than as succeeded or as failed are refused.
- `run --workflow` runs the workflows of the scenarios without a model, a provider or a key; with `--all` only the scenarios that have one. It refuses the options of a model and of the agent service, and a named scenario without a workflow. A run that ended as the scenario expects passes, with no model call, and a run that ended otherwise does not.
- The outcome of the runs of a workflow takes the end of the first run that ended otherwise than expected, so a success where a failure was expected stays a success.
- With the real SDK, the scenario `verify-modules` passes with its sample, which builds and tests both modules and names the test that fails, and passes with its workflow, which reports the success of `Billing` and the failure of `Stock` without a model call.
- The recordings of M14 replay with the outcomes of their reference, because `verify_change` is off by default.
