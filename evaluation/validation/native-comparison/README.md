# The comparison of the two forms

The scenarios of M14 with DeepSeek V4.1 Flash through the API of GapGPT, in the text protocol of the agent and in the native form of the provider, as the [roadmap of M16](../../../docs/planning/project_roadmap.md) plans it, and with the deployment of the model that GapGPT hosts in Iran in the native form. The [baseline with an API](../api-baseline/README.md) of M15 measured the text protocol on its own; this comparison runs both forms on one commit and at the same time.

| | |
|---|---|
| Date | 2026-12-18, from 10:36 to about 14:30 UTC |
| Agent | The commit `3c1e38a`, built once for all runs; every run worked in a session of the agent service, which the evaluation runner drove through its protocol (`--through-service`) |
| Models | `deepseek-v4.1-flash` and `gapgpt/deepseek-v4.1-flash` through `https://api.gapgpt.app/v1/` |
| Prices | 0.15 USD for a million input tokens and 0.60 USD for a million output tokens for `deepseek-v4.1-flash`, 0.14 and 0.55 USD for the deployment hosted in Iran |
| Settings | The shared settings of the scenarios, and [`settings-text.json`](settings-text.json) or [`settings-native.json`](settings-native.json): the form, the prices and a limit of 0.25 USD for every run |
| Runs | 2 of every scenario in each of the three arms, 54 in all; the arms ran at the same time |
| Machine | Windows, with the packages of a shared cache only |

```bash
export GAPGPT_API_KEY=...
dotnet run --project tools/MTPR.Agent.Evaluation --configuration Release -- run --all --live --provider gapgpt --model deepseek-v4.1-flash --key-variable GAPGPT_API_KEY --repeat 2 --through-service --settings evaluation/validation/native-comparison/settings-text.json --label "M16 comparison, text"
dotnet run --project tools/MTPR.Agent.Evaluation --configuration Release -- run --all --live --provider gapgpt --model deepseek-v4.1-flash --key-variable GAPGPT_API_KEY --repeat 2 --through-service --settings evaluation/validation/native-comparison/settings-native.json --label "M16 comparison, native"
dotnet run --project tools/MTPR.Agent.Evaluation --configuration Release -- run --all --live --provider gapgpt --model gapgpt/deepseek-v4.1-flash --key-variable GAPGPT_API_KEY --repeat 2 --through-service --settings evaluation/validation/native-comparison/settings-native.json --label "M16 comparison, native, hosted in Iran"
```

## Outcome

| | Text | Native | Native, hosted in Iran |
|---|---:|---:|---:|
| Passed | 18 of 18 | 17 of 18 | 17 of 18 |
| Model calls | 248 | 323 | 232 |
| Tool calls in one answer | 1.53 | 1.31 | 1.25 |
| Tool calls that could not be read | 17, in 9 runs | 1 | 0 |
| Final answers that were not accepted | 0 | 0 | 0 |
| Runs that fell back to the text protocol | - | 0 | 0 |
| Prompt tokens, from the cache | 1,791,599, 81% | 2,868,703, 83% | 1,456,085, 86% |
| Completion tokens, of reasoning | 200,381, 148,526 | 228,497, 177,334 | 59,241, 26,285 |
| Calls and share of the tokens of the reviewer | 28, 10.5% | 26, 6.3% | 20, 4.7% |
| Cost at the prices above | 0.389 USD | 0.567 USD | 0.236 USD |
| Time in the runs | 140 minutes | 152 minutes | 121 minutes |

| Scenario | What it shows | Text | Native | Hosted in Iran | Model calls, text | Model calls, native | Model calls, hosted in Iran |
|---|---|---:|---:|---:|---:|---:|---:|
| add-feature | A feature with its tests | 2 of 2 | 2 of 2 | 2 of 2 | 11, 9 | 14, 20 | 9, 10 |
| answer-question | An answer without a change | 2 of 2 | 2 of 2 | 2 of 2 | 4, 3 | 4, 5 | 6, 3 |
| change-several-files | A change in several files | 2 of 2 | 2 of 2 | 2 of 2 | 9, 15 | 14, 15 | 14, 12 |
| continued-task | A task that is continued after a limit | 2 of 2 | 1 of 2 | 2 of 2 | 11, 15 | 23, 45 | 13, 16 |
| denied-call | A call that the permissions deny | 2 of 2 | 2 of 2 | 2 of 2 | 12, 10 | 11, 11 | 11, 10 |
| fix-bug | A bug fix | 2 of 2 | 2 of 2 | 2 of 2 | 18, 12 | 21, 25 | 13, 17 |
| generate-tests | Test generation | 2 of 2 | 2 of 2 | 2 of 2 | 11, 12 | 17, 15 | 11, 31 |
| refactor | A refactoring | 2 of 2 | 2 of 2 | 2 of 2 | 19, 13 | 18, 22 | 13, 19 |
| use-knowledge | A task that needs the knowledge tools | 2 of 2 | 2 of 2 | 1 of 2 | 27, 37 | 20, 23 | 4, 20 |

- **Calls that can be read.** In the text protocol 17 tool calls in 9 of the 18 runs were written in another form than the protocol of the agent, as 9 calls in 8 runs were in the baseline of M15. The agent said so and executed nothing, and the model wrote the call again. In the native form one call could not be read: the model wrote a line feed into a string of the JSON arguments of `git`. The deployment hosted in Iran wrote none.
- **More rounds in the native form.** Per run that passed, the native form needed 19% more model calls, 16% more prompt tokens and 12% more cost than the text protocol: 16.4 model calls against 13.8, and 0.0242 against 0.0216 USD. The model makes fewer calls in one answer in the native form, 1.31 against 1.53, so the same work takes more rounds, and every round sends the conversation again. The native form needed more model calls in 7 of the 9 scenarios, as many in `denied-call`, and fewer in `use-knowledge`, where one run of the text protocol took 37 model calls, 7 of them for the reviewer.
- **The runs that did not pass**, neither of them because of its form:
  - `continued-task` in the native form (`run-8`): before the task began, the model ran its tests with `run_command`. The agent recorded the output of that build, which Git ignores, as changes of the task, and from then on every review and every coverage of the task failed with `Changed path ... is ignored by Git and cannot be reviewed`. The continued run reached its limit of 40 iterations; the task used 45 model calls, and its 35 tests passed. The defect is in the agent, in either form, and is fixed: a command no longer records what Git ignores. Without this run the native form used 278 model calls and 0.411 USD in 17 runs.
  - `use-knowledge` hosted in Iran (`run-17`): the fifth request could not be sent, in four attempts within seven seconds, and the run failed with `GapGPT request could not be sent`. The connection failed, not the agent; the retries of the settings can wait longer.
- **The cache.** 81% to 86% of the prompt tokens came from the cache of the service, in either form. The costs leave out its discount, so the bill of GapGPT is lower. The tools of the native form are sent with every request, as the text protocol sends their descriptions with its instructions, and the cache serves both.
- **No fallback.** The service took the tools of every first request, so no run of the native form went on with the text protocol.
- **The deployment hosted in Iran.** It answered the text protocol with nothing in the baseline of M15, because its server takes the calls that the model writes out of an answer to a request without tools. In the native form it passed 17 of 18 runs, the other one lost to the connection, with the fewest model calls, 69% fewer completion tokens per run, most of them reasoning tokens, and the lowest cost: 0.0137 USD per run that passed, against 0.0216 in the text protocol with `deepseek-v4.1-flash`.
- **Compared with M15.** The text protocol passed every scenario again, with 248 model calls against 264 and 0.39 USD against 0.51 in the baseline.

## The decision

The text protocol stays the default. With the model of the baseline both forms pass the scenarios; the native form could not read one call where the text protocol could not read 17, but the model then works in more rounds, and the agent finds back from a call that it cannot read in one round. The native form is chosen for a model with the setting `toolCalls`: for the deployment hosted in Iran, which answers in the native form only, and for a model whose calls in the text protocol go wrong more often than the calls of this one.

## What the comparison does not show

- It measured one model, twice for every scenario in each arm. The difference between two runs of one scenario is often larger than the difference between the forms, as in `use-knowledge`.
- The services of Anthropic and Google were not part of it; their protocols are covered by the tests and by the provider simulator.
- The three arms shared one machine, so the time of a run includes the time that it waited for the others.

## Interrupted runs

The first command of every arm stopped between 11:35 and 11:47 UTC, when the shell that had started it ended. One run of each arm was cut off before its checks: the text protocol in `generate-tests`, the native form in `denied-call` and the deployment hosted in Iran in `continued-task`. They have no result and were set aside. At 12:15 UTC a second command of each arm ran the scenarios that were left, starting with the one that was cut off, in the same directory and with the same build, so every scenario has its two runs.

The reports are those that the runner wrote: [text](report-text.md), [native](report-native.md) and [hosted in Iran](report-iran-hosted.md). The [results](results) are those of the runs, with the name of the user replaced by `user`, and with the events of the two runs that did not pass.

## No recordings

The runs called the service of the provider directly, so nothing recorded what the model answered, and the runs cannot be replayed. The events, the audit logs and the workspaces of the runs stayed on the machine that ran them.
