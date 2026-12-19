# The comparisons of M17

Two experiments with DeepSeek V4.1 Flash through the API of GapGPT, as the [roadmap of M17](../../../docs/planning/project_roadmap.md) plans them. The first compares the agent with and without `verify_change`, which verifies a change in one call. The second compares the agent with the workflow `dotnet.verify-module`, which does a routine check of two modules without a model. Each experiment ran both of its arms on one commit, and the second is reported apart from the first.

| | |
|---|---|
| Date | 2026-12-18, 23:29 UTC, to 2026-12-19, 19:50 UTC, in two parts |
| Agent | The commit `4f461ac`, built once for all runs. The runs of the agent worked in a session of the agent service, which the evaluation runner drove through its protocol (`--through-service`); the workflow ran in the session host of the evaluation runner |
| Model | `deepseek-v4.1-flash` through `https://api.gapgpt.app/v1/` |
| Prices | 0.15 USD for a million input tokens and 0.60 USD for a million output tokens |
| Settings | The shared settings of the scenarios, and [`settings-baseline.json`](settings-baseline.json) or [`settings-verify-change.json`](settings-verify-change.json): the text protocol, the prices, a limit of 0.25 USD for every run, and `verifyChange`, in which alone the two files differ |
| Runs | 5 of every scenario of M14 in each arm of the first experiment, 90 in all; 5 runs of `verify-modules` with the agent and 5 with its workflow in the second |
| Machine | Windows, with the packages of a shared cache only. Four commands at a time in the first experiment, two for each arm; one at a time in the second |

```bash
export GAPGPT_API_KEY=...
dotnet run --project tools/MTPR.Agent.Evaluation --configuration Release -- run add-feature answer-question change-several-files continued-task denied-call fix-bug generate-tests refactor use-knowledge --live --provider gapgpt --model deepseek-v4.1-flash --key-variable GAPGPT_API_KEY --repeat 5 --through-service --settings evaluation/validation/verify-change-comparison/settings-baseline.json --label "M17 comparison, baseline"
dotnet run --project tools/MTPR.Agent.Evaluation --configuration Release -- run add-feature answer-question change-several-files continued-task denied-call fix-bug generate-tests refactor use-knowledge --live --provider gapgpt --model deepseek-v4.1-flash --key-variable GAPGPT_API_KEY --repeat 5 --through-service --settings evaluation/validation/verify-change-comparison/settings-verify-change.json --label "M17 comparison, verify_change"
dotnet run --project tools/MTPR.Agent.Evaluation --configuration Release -- run verify-modules --live --provider gapgpt --model deepseek-v4.1-flash --key-variable GAPGPT_API_KEY --repeat 5 --through-service --settings evaluation/validation/verify-change-comparison/settings-baseline.json --label "M17 routine, agent"
dotnet run --project tools/MTPR.Agent.Evaluation --configuration Release -- run verify-modules --workflow --repeat 5 --label "M17 routine, workflow"
```

## The first experiment: the verification of a change in one call

The arms differ in one setting. With `verifyChange` the agent is offered `verify_change` beside the single tools, and its instructions verify a change with it. A round of verification builds, runs every test and reviews one state of the code, with the single tools or in one call of `verify_change`, and ends with its review. It counts when that review followed a build that passed and a run of every test that passed: a review without them is no round. The model calls of a round are the model calls of the agent in which its calls were made. The [operations guide](../../../docs/operations/m17_verified_workflows.md#reading-the-report) says how the report counts them.

| | Baseline | verify_change |
|---|---:|---:|
| Passed | 44 of 45 | 43 of 45 |
| Successes that were none | 0 | 0 |
| Model calls in a round of verification | 2.56 | 1.01 |
| Rounds of verification, and their model calls | 59, 151 | 68, 69 |
| Reviews, and those that ended no round | 68, 9 | 68, 0 |
| Calls of `verify_change` | 0 | 70 |
| Model calls, of the agent and of the reviewer | 592: 525 and 67 | 465: 397 and 68 |
| Model calls of a run that passed, of the agent and of the reviewer | 13.4: 11.9 and 1.5 | 10.7: 9.1 and 1.6 |
| Tool calls | 936 | 893 |
| Tool calls that could not be read | 30 | 33 |
| Prompt tokens, from the cache | 4,114,911, 83% | 2,951,530, 77% |
| Completion tokens, of reasoning | 561,960, 427,596 | 541,254, 425,837 |
| Share of the tokens of the reviewer | 12.4% | 16.3% |
| Cost at the prices above | 0.954 USD | 0.767 USD |
| Cost of a task that succeeded | 0.0217 USD | 0.0178 USD |
| Time in the runs, and of a run that passed | 279 minutes, 6.3 | 273 minutes, 6.3 |
| Requests for approval, and time of a person | 0, none | 0, none |

| Scenario | What it shows | Passed, Baseline | Passed, verify_change | Model calls, Baseline | Model calls, verify_change | In a round, Baseline | In a round, verify_change | Cost of a pass, Baseline | Cost of a pass, verify_change |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|
| add-feature | A feature with its tests | 5 of 5 | 4 of 5 | 18, 15, 9, 8, 10 | 3, 6, 6, 6, 20 | 2.7 | 1.0 | 0.0144 | 0.0260 |
| answer-question | An answer without a change | 5 of 5 | 5 of 5 | 3, 5, 3, 4, 4 | 5, 3, 5, 4, 5 | - | - | 0.0030 | 0.0035 |
| change-several-files | A change in several files | 5 of 5 | 5 of 5 | 10, 11, 11, 20, 18 | 16, 15, 13, 11, 12 | 2.6 | 1.0 | 0.0223 | 0.0187 |
| continued-task | A task that is continued after a limit | 5 of 5 | 5 of 5 | 12, 12, 12, 30, 12 | 12, 10, 12, 11, 10 | 2.4 | 1.0 | 0.0321 | 0.0208 |
| denied-call | A call that the permissions deny | 5 of 5 | 5 of 5 | 10, 11, 10, 8, 8 | 7, 7, 7, 9, 10 | 2.4 | 1.0 | 0.0090 | 0.0075 |
| fix-bug | A bug fix | 4 of 5 | 5 of 5 | 13, 16, 23, 11, 2 | 14, 9, 17, 14, 14 | 2.5 | 1.0 | 0.0254 | 0.0205 |
| generate-tests | Test generation | 5 of 5 | 5 of 5 | 12, 19, 17, 11, 11 | 8, 11, 10, 11, 20 | 2.4 | 1.1 | 0.0231 | 0.0194 |
| refactor | A refactoring | 5 of 5 | 4 of 5 | 16, 16, 18, 28, 21 | 9, 3, 9, 9, 15 | 2.9 | 1.0 | 0.0327 | 0.0139 |
| use-knowledge | A task that needs the knowledge tools | 5 of 5 | 5 of 5 | 15, 15, 14, 13, 27 | 14, 11, 14, 16, 12 | 2.4 | 1.0 | 0.0340 | 0.0311 |

The model calls of a scenario are those of its five runs in their order, the model calls in a round are those of its rounds of verification, and the cost of a pass is the cost of its five runs for every run that passed, in USD.

- **The primary measure.** A round of verification took 2.56 model calls of the agent without the tool and 1.01 with it: 151 model calls in 59 rounds against 69 in 68. It is lower in every scenario that verifies a change, 2.4 to 2.9 against 1.0 to 1.1. No round of the baseline took one model call: 26 took two, and 33 took three. Counted in the same way, the runs of the [baseline of M15](../api-baseline/README.md) took 2.44 model calls in a round, 78 in 32 rounds, and the text arm of the [comparison of M16](../native-comparison/README.md) 2.64, 74 in 28. The 1.9 that the proposal of M17 quoted was a first count, which the definition of the report replaces.
- **Reviews that ended no round.** Nine of the 68 reviews of the baseline are in no round, because the agent had not built the state that they reviewed: seven followed a run of every test alone, and two followed neither a build nor a test run of their own. With the tool no review is without its build and its test run, so each of its 68 reviews ended a round. The model calls of those nine reviews and of the test runs before them, 15, are among the model calls of their runs and in no round.
- **How the tool was used.** The agent called `verify_change` 70 times and verified every change with it: no run of that arm built or reviewed with a single tool. 68 calls verified the change. 2 stopped at the test run, which failed, and ran no review; the agent fixed the cause and verified again. The single `run_tests` stayed in use for what it is kept for, the tests before a change and a bug that is reproduced: 21 runs, 4 of them with a filter.
- **Fewer rounds with the model.** A run needed 21% fewer model calls with the tool, 10.3 against 13.2, and 28% fewer prompt tokens, because every model call sends the conversation again. The interval of a bootstrap for the model calls of a run is 0.66 to 0.95 of the baseline. The model calls were fewer in the 8 scenarios that change code, and not in `answer-question`, which verifies nothing.
- **The cost.** The 45 runs cost 0.767 USD with the tool and 0.954 USD without it, 0.0178 against 0.0217 USD for a task that succeeded, 18% less. With 45 runs in each arm this lies within the spread of the runs: the interval of a bootstrap for the cost of a run is 0.58 to 1.09 of the baseline. The cache of the service served 83% of the prompt tokens of the baseline and 77% with the tool, and the costs leave out its discount.
- **The reviewer.** Both arms reviewed 68 times, with 67 and 68 model calls of the reviewer. The verification does not review more often; the share of the reviewer in the tokens rose from 12.4% to 16.3% because the agent used fewer.
- **The time.** A run that passed took 6.3 minutes in both arms. The build, the tests and the review take the time, and the tool runs the same three.
- **No success that was none.** No run of either arm ended as succeeded without passing its checks. The three runs that did not pass, `fix-bug` in the baseline and `add-feature` and `refactor` with the tool, ended after two or three model calls with `The language model returned an empty response.`: the service answered with nothing, which fails a run in either arm.
- **The time of a person.** None. The scenarios approve what the permissions leave to the user, and no run of either arm asked.
- **Calls that cannot be read.** 30 tool calls of the baseline and 33 with the tool were written in another form than the text protocol of the agent, as in the comparison of M16. The agent said so, and the model wrote them again.

### What the comparison does not show

- It measured one model in the text protocol, five times for every scenario in each arm. The difference between two runs of one scenario is often larger than the difference between the arms: `add-feature` with the tool took 6, 6, 6 and 20 model calls.
- The effect on the cost is not established. The model calls and the prompt tokens of a run are lower beyond the spread of the runs; the cost is lower within it.
- The arms shared one machine and ran at the same time, so the time of a run includes the time that it waited for the others.
- The native form, the deployment that GapGPT hosts in Iran and the services of Anthropic and Google were not part of it.

## The second experiment: a routine task without a model

The scenario `verify-modules` asks for a routine: build and test the modules `Billing` and `Stock`, one at a time, say for each whether it passed, name every test that fails, and change nothing. The tests of `Billing` pass, and one test of `Stock` fails. The agent does it in the read-only mode with rules that allow the build and the tests. The workflow `dotnet.verify-module` runs once for each module, under the same permissions, without a provider, the simulator or a key.

| | The agent | The workflow |
|---|---:|---:|
| Passed | 5 of 5 | 5 of 5 |
| Successes that were none | 0 | 0 |
| Model calls of a run | 6.6: 7, 7, 8, 7, 4 | 0 |
| Tool calls of a run | 11.6 | 4 |
| Tokens of a run | 41,426 | 0 |
| Cost of a run | 0.0071 USD | 0 |
| Time of a run | 3.8 minutes | 2.2 minutes |
| Of it in the model, and in the tools | 0.5 and 3.3 minutes | 0 and 2.2 minutes |
| Requests for approval | 0 | 0 |

- **Both arms did the routine.** Every run of either arm said that `Billing` passes, named `Ship_Should_LeaveTheRest` as the test of `Stock` that fails, and changed nothing.
- **The workflow called no model.** The audit log of each of its runs records two builds, two test runs and no model call: a real success and a real failure, without a provider.
- **What the agent spent on it.** 6.6 model calls, 41,426 tokens and 0.0071 USD for a run. It read the repository before it built: 24 calls of `read_file`, 7 of `list_directory` and 5 of `analyze_repository` in 5 runs, beside 10 builds and 11 test runs.
- **The time.** The workflow took 2.2 minutes and the agent 3.8. Half a minute of the difference is the model; the rest are the tools of the agent, which read the repository, and whose test run also collects the coverage that a review needs. Each arm ran alone on the machine.
- **What the workflow does not do.** It answers one question, for a module whose test project has its name. It verifies no change, completes no task and allows no merge, and it says so.

## The runs that were set aside

At about 01:35 UTC on 2026-12-19 the balance of the account at GapGPT was used up, and the service refused every request with `403 Insufficient balance`. 25 runs of the first experiment ended there, 12 of the baseline and 13 with the tool, most of them before their first model call. They have a result that says so, cost 0.045 USD, and were set aside. On the same day from 17:59 UTC their scenarios ran again with the same build, the same settings and the same commands, into the same directories: `denied-call` 4 and 5 times, `refactor` 3 times and `use-knowledge` 5 times in each arm. The 65 runs that had ended before the refusals stay as they are, the three with an empty answer among them, so every scenario has its five runs in each arm. The agent arm of the second experiment ran after them, and its workflow arm before.

## The decision

Recorded in the [roadmap](../../../docs/planning/project_roadmap.md) on 2026-12-19.

- **`verify_change` stays, as a setting that is off by default.** It did what it was built for: a round of verification took one model call in place of 2.6, in every scenario, a run took a fifth fewer model calls and more than a quarter fewer prompt tokens, and no run of 45 claimed a success that was none. The default follows after the same comparison with a second model or in the native form, because one model is the evidence of today, the effect on the cost lies within the spread, and a default changes the instructions of every coding run.
- **No engine for workflows.** A routine without a model saved 6.6 model calls, 0.0071 USD and a minute and a half for a check of two modules. That is real, and it is the saving of one routine that a host has to choose by its name, where the first experiment saved model calls inside every task that changes code. So no definition format, no catalog that can be changed, no workflow extracted from a recorded run and no matching of a task follow from it. A workflow stays a definition in the code that a host chooses by its name, and the next one is added only with a comparison like this one.
- **What a workflow is for** is certainty and not the money: it needs no key, cannot get an empty answer, and reports in the same way every time. A kind of task for workflows in the protocol of the service follows with the desktop application, when a check that needs no key is a capability of its own there, and `pr.collect-evidence` follows only when a measurement shows the model calls that it would save.

## Reports, results and recordings

The reports are those that the evaluation wrote for the runs that count: the [baseline](report-baseline.md) and [`verify_change`](report-verify-change.md) of the first experiment, and the [agent](report-routine-agent.md) and the [workflow](report-routine-workflow.md) of the second. The [results](results) are those of the runs, ordered by scenario and start, with the name of the user replaced by `user`; the field `run` of a result holds the number that the run had in the directory of its command.

The rounds of verification of the results and of the reports were counted again from the audit logs of the runs, with the counter of the evaluation as it is now. A first count had taken every review for the end of a round, also the nine reviews of the baseline that no build of their state came before, which gave the baseline 68 rounds with 2.44 model calls in a round. The count changed the two fields of the rounds in the results of eight runs of the baseline, and nothing else; the rounds of the runs with the tool are the same in both counts.

The runs called the service of the provider directly, so nothing recorded what the model answered, and the runs cannot be replayed. The events, the audit logs and the workspaces of the runs stayed on the machine that ran them.
