# M17 — Verified Workflows: Operations

- [Back to index](index.md)

## Scope

This guide is for whoever runs the agent, the agent service or the evaluation and chooses one of the two experiments of M17: `verify_change`, which verifies a change in one call of the agent, and the workflow `dotnet.verify-module`, which builds and tests a module without a model. It says how each one is switched on, what it records, and how the comparisons are run and read. How the code is built up is described in the [coding guide](../coding/m17_verified_workflows.md).

## `verify_change`

### Switching it on

The setting `verifyChange` of the configuration of M12 switches the tool on. It is off by default.

```json
{
  "model": "deepseek-v4.1-flash",
  "verifyChange": true
}
```

The environment variable `MTPR_AGENT_VERIFYCHANGE` replaces it, as every setting of M12 can be replaced; it takes `true` or `false`. The setting belongs to the configuration, so a run and the service that starts it choose it, and a client changes it as it changes any setting.

- **The read-only mode** is never offered the tool, whatever the setting says: an agent that only reads has no change to verify.
- **The single tools stay.** `build_project`, `run_tests` and `review_code` are offered as before, for a bug that is reproduced and for the tests before the first change. The instructions of a coding run tell the model to verify a change with `verify_change`.

### What it does

One call builds the target, runs every test of the same target and reviews the changes, and stops at the first step that fails, is refused or leaves no evidence, with the step and the reason. The target can be written in any way that names the project, such as `./tests/App.Tests.csproj`; the file system decides whether another case of its letters names it too. Every step is a tool call of its own:

- **Permissions and approvals.** A step is allowed, asked for or refused as the single tool is: the rules for `build_project` and `run_tests` decide the steps, and a user who answers approvals sees each step. A rule for `verify_change` decides only whether the agent may start a verification; it allows none of its steps.
- **Limits.** The limit of the tool calls and the time of the tools count the steps and not the composite call. A verification therefore uses three calls of the limit, as the single tools do.
- **Events.** A client sees `verify_change (call-3-1)` start, then every step with the identifier `call-3-1.1` to `call-3-1.3`, and then the end of the verification.
- **The reviewer.** The review step calls the independent reviewer where the configuration requires it, so a verification is no run without a model call. Its review is not cached.
- **Not a completion.** A verified change is not a completed task: `complete_task` still decides, and a change after the verification needs another one.
- **Cancellation.** A run that is cancelled during a verification ends as cancelled, and the verification claims nothing: also when the step that ran at that time ended normally, and also after the review.

### What the audit log records

The entries `tool.called` of the steps carry `parent`, the identifier of the composite call, and the entry of the composite call, written after its steps, carries `composite: true`. A reader of the log that counts the calls counts the steps and leaves out the composite call, as the evaluation does. A step that was refused is recorded as refused, with its reason, and is given to the independent reviewer as a call that the agent was not allowed to make.

## The workflow `dotnet.verify-module`

### What it does

The workflow takes the name of a module, finds its one test project, a test project whose name is the name of the module or the name of the module followed by `.Tests`, and builds and tests it with the tools of the agent. It stops before any command when the module has no test project or several. Its success means that the build and every test of that project passed, and nothing more: it verifies no change, completes no task and allows no merge.

The workflow calls no model and needs no provider and no key. Its steps go through the sandbox, the permissions, the approvals, the limits and the audit log of the configuration, as the steps of the agent do: a configuration in the read-only mode needs rules that allow `build_project` and `run_tests`. A workflow that is stopped ends as cancelled, also when the step that ran at that time ended normally: it then starts no further step and reports no success.

### Running it

A host runs it in a session of the session host with `SessionTask.Workflow("dotnet.verify-module", "<module>")` and no model. The agent service and the console client do not offer it yet: by the decision of M17 a kind of task for workflows in the protocol follows with the Desktop Application Track, when a check that needs no key is a capability of its own there.

The evaluation runs it for a scenario that names it:

```bash
dotnet run --project tools/MTPR.Agent.Evaluation --configuration Release -- run verify-modules --workflow --repeat 5 --label "workflow"
```

`--workflow` runs the workflow of every named scenario in place of the agent; with `--all` it runs the scenarios that have one. It refuses the options of a model and of the agent service, and a named scenario without a workflow.

## Reading the report

The report of the evaluation shows, in addition to what it showed before:

| Where | What |
|---|---|
| The first lines | The cost of the runs and the cost of a run that passed, when the cost of every run is known; the runs that did not pass are part of the price of the one that did |
| Scenarios, `False successes` | The runs that ended as succeeded and did not pass their checks |
| Runs, `Answers` | `workflow (none, none)` for a run of a workflow, whose form is `none` |
| Verification | For every run the calls of `verify_change`, the rounds of verification and their model calls, and for all runs the model calls in a round |

A round of verification builds, runs every test and reviews one state of the code, with the single tools or in one call of `verify_change`, and ends with its review. It counts when that review followed a build that passed and a run of every test that passed, the latest of the round. A review without them is no round, such as a review after a test run alone or a review that is repeated, and neither is a round that a change ended before its review; so a run can have more reviews than rounds. A call that was refused, a filtered test run and a review that failed are no part of a round. Its model calls are the model calls of the agent in which its calls were made; the calls of the reviewer are counted apart, in the tokens.

The tool calls of a run count the steps of a composite call and not the composite call, so both arms of a comparison count every build, test run and review once; the table of the tools lists `verify_change` with its calls.

## The comparisons

The comparisons lie in [`evaluation/validation/verify-change-comparison`](../../evaluation/validation/verify-change-comparison/README.md), with their settings, results and reports, and the decision on the next step of workflows is recorded there and in the [roadmap](../planning/project_roadmap.md). Both ran with DeepSeek V4.1 Flash through the API of GapGPT, on one commit.

- **The first experiment** ran the scenarios of M14 five times in each arm, with [`settings-baseline.json`](../../evaluation/validation/verify-change-comparison/settings-baseline.json) and with [`settings-verify-change.json`](../../evaluation/validation/verify-change-comparison/settings-verify-change.json), which differ only in `verifyChange`: one model, the text protocol, the same reviewer, budget, permissions and start.
- **The second experiment** ran the scenario `verify-modules` five times with the agent and five times with its workflow.

```bash
export GAPGPT_API_KEY=...
dotnet run --project tools/MTPR.Agent.Evaluation --configuration Release -- run add-feature answer-question change-several-files continued-task denied-call fix-bug generate-tests refactor use-knowledge --live --provider gapgpt --model deepseek-v4.1-flash --key-variable GAPGPT_API_KEY --repeat 5 --through-service --settings evaluation/validation/verify-change-comparison/settings-verify-change.json --label "M17 comparison, verify_change"
```

| The first experiment | Without the tool | With `verify_change` |
|---|---:|---:|
| Passed | 44 of 45 | 43 of 45 |
| Successes that were none | 0 | 0 |
| Model calls in a round of verification | 2.56 | 1.01 |
| Model calls of a run that passed | 13.4 | 10.7 |
| Cost of a task that succeeded | 0.0217 USD | 0.0178 USD |
| Time of a run that passed | 6.3 minutes | 6.3 minutes |

| The second experiment | The agent | The workflow |
|---|---:|---:|
| Passed | 5 of 5 | 5 of 5 |
| Model calls of a run | 6.6 | 0 |
| Cost of a run | 0.0071 USD | 0 |
| Time of a run | 3.8 minutes | 2.2 minutes |

- The tool saves rounds with the model and not time: the build, the tests and the review take as long as before.
- The three runs that did not pass got an empty answer of the service, which fails a run with or without the tool.
- The lower cost lies within the spread of the runs, so the comparison does not establish it.
- `verify_change` therefore stays off by default until a second model confirms it. Switch it on for a model with the setting above, and compare the section `Verification` of the report of your own runs.
