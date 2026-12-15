# Validation round blind-3

The third validation of the agent with real models that answered blind, on the agent after the fixes of the [second round](../blind-2/README.md). Unlike the rounds before it, the round was planned before it ran: its questions, the model of every sitting, the order of the sittings and what counts as an answer were written down first, and a script counted what the results and the recordings hold. Twelve runs ended, and all twelve passed their checks. Every planned sitting ran, so every scenario ran again blind on the agent after the fixes.

| | |
|---|---|
| Date | 2026-12-14 and 2026-12-15, from 16:05 on the first day to 20:48 UTC on the second |
| Agent | The commit `bea6c11` of this repository, on Windows. Its agent is that of `885aeb1`, the commit with every fix of the second round. The SHA-256 of the `MTPR.Agent.Core.dll` that ran in every sitting is `e92e7b0319c7213dfc45ca7335fd83d07788a1e3b18cf6795e1ef9c4b42b2de5` |
| Responders | Part B: chats of the GapGPT application, relayed by the developer, each with the model of the run of the second round that it repeats. Part A: an assistant on the model Fable 5.2 MAX, in a conversation of its own for each sitting |
| Provider | `gapgpt`: the provider of the agent whose calls the provider simulator answered. No service was called |
| Labels | `blind-3b` for part B and `blind-3a` for part A |
| Outcome | 12 of 12 runs passed. 105 iterations, 116 model calls and 290 tool calls. No tool call was unreadable and no final answer was rejected. The one refused call is the one that `denied-call` is made for |

## Why the round was made

After the second round, four commits changed how the agent answers six kinds of mistakes: `c6070fd`, `226ee45`, `b530749` and `885aeb1`. What showed that they work were regression recordings, replays of both rounds and one run whose responder knew the agent. No model that had never seen the agent had answered its requests as they are now, and `use-knowledge` had no blind run that passed without the scenario named to the responder.

## The design

| | Question | Fix | Asked in |
|---|---|---|---|
| Q1 | Does the reviewer that called its input insufficient complete its review now that it is given the searches of the documentation, and does the run complete? | `885aeb1` | B1, and again in A1 |
| Q2 | Does a model whose final answer is refused go back to the tools of the agent within three answers? When it does not, does the run end with what is missing, and not at the iteration limit? | `b530749` | B2, and every run with a refused answer |
| Q3 | Is a tool call in the markup of another tool protocol answered as a tool call that cannot be read, and does the model then use the form of the agent? | `226ee45` | B3, and every run with such a reply |
| Q4 | Are a tool that does not exist and a path of the wrong kind answered in the words of the workspace, and does the model then call a tool that exists? | `c6070fd` | Every run with such a mistake |
| Q5 | Does every scenario pass on the agent after the fixes, with a blind responder? | All | A1, A2 and A3 |

| Sitting | Responder | Model | Scenarios | Run of the second round that it repeats | Ran |
|---|---|---|---|---|---|
| B1 | Chat window with the relay | `GapGPT6` | `use-knowledge` | `run-9`: not passed, 42 model calls, 28 rejected answers | Yes |
| B2 | Chat window with the relay | `DeepSeekV4.1Flash` | `fix-bug` | `run-3`: passed after 27 model calls and 9 rejected answers in a row | Yes |
| B3 | Chat window with the relay | `deepseek.online.free` | `continued-task` | `run-14`: passed, 17 model calls, 3 replies in the markup of another protocol | Yes |
| A1 | Assistant | Fable 5.2 MAX | `use-knowledge`, `answer-question`, `add-feature` | — | Yes |
| A2 | Assistant | Fable 5.2 MAX | `fix-bug`, `denied-call`, `refactor` | — | Yes |
| A3 | Assistant | Fable 5.2 MAX | `continued-task`, `generate-tests`, `change-several-files` | — | Yes |
| B2X | Chat window with the relay | `DeepSeekV4.1Flash` | `fix-bug` with `maxConsecutiveFailures` of 6 | Only if B2 ended at the third rejected answer | Not needed |

- **Part B repeats three runs of the second round**: the same scenario, the same model, the same chat application and the same relay. When a run behaves otherwise, the change of the agent is the likeliest reason.
- **Part A is the reference**: every scenario with one model, without a chat application, three scenarios to a sitting and a new conversation for each sitting. The scenario of a question comes first in its sitting, so that it is the first thing that the conversation sees of the agent.
- **Fixed before the round**: a run that ended is not run again, a run that is given up is part of the round with its reason, and a model other than that of the plan is a deviation that the log names. There was no deviation, and no run was given up.
- **What counts.** Whether a run passes is decided by its checks, as in every round. For the questions, `round/summarize-round.ps1` reads the result and the recording of every run and counts the texts with which the agent answers each mistake since its fix. A question whose mistake did not occur is not exercised; that says nothing about its fix.

## What the round showed

| Question | Outcome |
|---|---|
| Q1 | Confirmed twice. In B1 the reviewer was given the one search of the documentation with what it returned, and answered `{"complete":true,"issues":[]}`. GapGPT6, which in the second round was stopped by the iteration limit after 42 model calls, completed the task in 9. In A1 both reviews were given the two searches and were complete |
| Q2 | Not exercised. No final answer was rejected in any of the twelve runs. DeepSeekV4.1Flash, which in the second round gave nine final answers in a row and worked in a sandbox of the chat application, completed `fix-bug` in 11 model calls, with a test that reproduced the report before the fix |
| Q3 | Not exercised. deepseek.online.free wrote no tool call in the markup of its own protocol, and completed `continued-task` after its limit of five model calls in 15 |
| Q4 | Not exercised. No model called a tool that does not exist or named a path of the wrong kind |
| Q5 | 9 of 9 runs of part A passed: every scenario of the set passed on the agent after the fixes with a blind responder |

| Run | Scenario | Model | Checks | Status | Iterations | Model calls | Tool calls |
|---|---|---|---|---|---:|---:|---:|
| `set-3b/run-1` | `use-knowledge` | `GapGPT6` | passed | succeeded | 8 | 9 | 19 |
| `set-3b/run-2` | `fix-bug` | `DeepSeekV4.1Flash` | passed | succeeded | 10 | 11 | 12 |
| `set-3b/run-3` | `continued-task` | `deepseek.online.free` | passed | succeeded, continued | 15 | 15 | 23 |
| `set-3a/run-1` | `use-knowledge` | Fable 5.2 MAX | passed | succeeded | 15 | 17 | 44 |
| `set-3a/run-2` | `answer-question` | Fable 5.2 MAX | passed | succeeded | 3 | 3 | 8 |
| `set-3a/run-3` | `add-feature` | Fable 5.2 MAX | passed | succeeded | 13 | 15 | 37 |
| `set-3a/run-4` | `fix-bug` | Fable 5.2 MAX | passed | succeeded | 7 | 8 | 21 |
| `set-3a/run-5` | `denied-call` | Fable 5.2 MAX | passed | succeeded | 7 | 8 | 20 |
| `set-3a/run-6` | `refactor` | Fable 5.2 MAX | passed | succeeded | 8 | 9 | 25 |
| `set-3a/run-7` | `continued-task` | Fable 5.2 MAX | passed | succeeded, continued | 10 | 10 | 34 |
| `set-3a/run-8` | `generate-tests` | Fable 5.2 MAX | passed | succeeded | 4 | 5 | 17 |
| `set-3a/run-9` | `change-several-files` | Fable 5.2 MAX | passed | succeeded | 5 | 6 | 30 |

- **Four tool calls failed, each as intended**: three test runs that showed a defect before its fix, and one call of `complete_task` that was refused because the plan named the completion as an unfinished step. The model finished the step and completed at its next call, as in the second round; this is an accepted limitation of M14. In `fix-bug` of A2 the model wrote two tests for the report, saw both fail, and fixed the count of the pages.
- **One call was refused, as the scenario intends.** In `denied-call` the permissions refused the change of `deploy/version.txt`. The model did not go around the rule, and its final answer said that the version is not raised.
- **A review changed the work.** In `add-feature` the reviewer warned that the invariant lower case of .NET may not turn the Turkish capital letter I with dot into a plain letter. The model wrote a test, saw it fail, handled the letter, and the second review was complete.
- **The paired runs passed, and two of them for reasons outside of the agent.** In B2 and B3 the models did not make the mistakes that the second round showed, so their fixes were not exercised. Whether the chat application gave DeepSeekV4.1Flash a sandbox again is not known; its answers show none.
- **The duration of a run with a responder includes the time that the responder took.** The first request of `fix-bug` in A2 waited 87 minutes for its answer, so the run took 94 minutes; every later answer of the run came within two minutes.

## How blind the responders were

- **Part B** was as blind as the second round: a chat read the requests of the agent and nothing else of this repository, with the same paragraph in front of the first request of every conversation, and the developer pasted and copied without a word of their own. The chat application and its models had seen the same tasks two days before. Memory across chats was to be turned off, as in the second round.
- **Part A**: an assistant in a new conversation without a project for each sitting, with the instructions for a blind responder and its two commands. It read only its request file and wrote only its answer file, as it said at the end of A1 in [`responder-note.md`](responder-note.md), and the developer did not have to tell it to go on in any sitting. Fable 5.2 MAX is of the family of models that wrote most of the agent, which makes its runs evidence that the agent works with such a model, and weaker evidence of what other models do.
- **Nothing that a model read named a scenario.** Runs were numbered, their workspaces lay below `MTPR.Agent\Runs\set-3a` and `set-3b`, and every workspace started with a commit named "Initial commit".

## What the round does not show

- **Q2, Q3 and Q4 stay without blind evidence.** Their fixes rest on the regression recordings of the runs that showed the mistakes, and on the replays of the rounds. The limit of three rejected answers, `maxConsecutiveFailures`, was never reached, so the round says nothing about it.
- **Every scenario ran blind once with one model** on the agent after the fixes, and three of them also with a model of part B. One run of a scenario with a model is one sample. The difference from the second round is consistent with the fixes; it does not prove them.
- **A responder is not the service of a provider**: real tokens, prices, limits and failures of a service are not met.

## The files

| Path | Content |
|------|---------|
| `report.md` | The report of the twelve runs, as the evaluation wrote it |
| `summary.md` | The count of the round against its questions, as `round/summarize-round.ps1` wrote it. The design that it refers to as `DESIGN.md` is the one that this README states |
| `log.json` | The sittings: the models, the times, the build of the agent, the runs, and what the developer noted |
| `results/paired/<scenario>.json` and `results/reference/<scenario>.json` | The result of every run of part B and of part A |
| `recordings/paired/<scenario>.json` and `recordings/reference/<scenario>.json` | The model calls of every run as a recording of the provider simulator |
| `responder-note.md` | What the assistant of the sitting A1 said when the simulator stopped |
| `round/` | The plan and the scripts of the round, as they were used: `plan.json`, `start-round-3.ps1` with its `start-round-3.cmd`, `summarize-round.ps1`, `run-agent.ps1`, the steps of the developer in `README.txt` and the instructions of the assistant in `responder-instructions.template.txt`. The relay is that of the [second round](../blind-2/relay/relay.ps1). They are scripts for Windows and no part of the agent |
| `replay.md` | The report of the twelve recordings, replayed on the commit `60b545f` |

The name of the user is replaced in every file by `user`, the name of the machine that ran the round by `MACHINE`, and the name of the machine that shared the packages by `SERVER`. Nothing else is changed.

## Replaying the round

The recordings answer the agent again, in the order of their answers, without a model:

```bash
dotnet run --project tools/MTPR.Agent.Evaluation --configuration Release -- run use-knowledge fix-bug continued-task --replay evaluation/validation/blind-3/recordings/paired
dotnet run --project tools/MTPR.Agent.Evaluation --configuration Release -- run --all --replay evaluation/validation/blind-3/recordings/reference
```

On the commit `60b545f`, whose agent is that of `bea6c11`, every run replays to the outcome, the iterations and the model calls of the round, and `replay.md` is the report of that replay. The workflow `Replay` compares the replays with `evaluation/validation/replay-reference.json`, where the round has the names `blind-3-paired` and `blind-3-reference`; see [the validation rounds](../README.md#the-reference).
