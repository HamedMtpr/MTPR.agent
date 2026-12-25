# Validation rounds

The runs of the agent with a real model as the responder, as the [operations guide of M14](../../docs/operations/m14_live_model_validation.md#what-the-validation-showed) describes them. A round is a directory with its report, with the results and with the recordings of its runs.

| Round | Date | Agent | Responder | Outcome |
|-------|------|-------|-----------|---------|
| [`blind-1`](blind-1/README.md) | 2026-12-11 | The commit `ff7216e` | An assistant on the model Fable 5.2 MAX, in a conversation of its own | 9 of 9 runs passed |
| [`blind-2`](blind-2/README.md) | 2026-12-11 and 2026-12-12 | The commit `e195f88` | Chats of the GapGPT application with six models, relayed by the developer | 8 of 9 runs passed |
| [`blind-3`](blind-3/README.md) | 2026-12-14 and 2026-12-15 | The commit `bea6c11`, with every fix of the second round | Three runs of the second round again, with their models in the GapGPT application; and an assistant on the model Fable 5.2 MAX | 12 of 12 runs passed; every scenario ran |
| [`api-baseline`](api-baseline/README.md) | 2026-12-17 | The commit `0ba6506`, through the agent service of M15 | No responder: DeepSeek V4.1 Flash through the API of GapGPT, every scenario twice | 18 of 18 runs passed |
| [`native-comparison`](native-comparison/README.md) | 2026-12-18 | The commit `3c1e38a` of M16, through the agent service | No responder: the same model, every scenario twice in the text protocol and twice in the native form, and twice in the native form on the deployment that GapGPT hosts in Iran | 18 of 18 runs passed in the text protocol, 17 of 18 in the native form, and 17 of 18 on the deployment in Iran |
| [`verify-change-comparison`](verify-change-comparison/README.md) | 2026-12-18 and 2026-12-19 | The commit `4f461ac` of M17, through the agent service | No responder: the same model, every scenario of M14 five times without and five times with `verify_change`; and a routine check with the agent and with its workflow, five times each | 44 of 45 runs passed without the tool and 43 of 45 with it; every run of the routine passed |
| [`conversations`](conversations/README.md) | 2026-12-25 | The commits `88263fa` and `4639714` of D2, through the agent service | No responder: the same model, in conversations of three messages, whose model calls were recorded | 6 of 6 runs passed |

- **A round is kept as it was.** Its report and its results are those of its day and of its agent. The name of the user and the name of the machine are replaced, and each round says what else was.
- **A run that did not pass is part of its round**, and so is the name of every run that was given up.
- **The baseline with an API of M15 and the comparisons of M16 and M17 have no recordings**: their runs called the service of the provider directly. Their reports and their results show what a model without a person in between achieves, and they cannot be replayed. Since D2 the evaluation runner records the model calls of every such run, so the conversations have recordings.

## The reference

The recordings of the three blind rounds and of the conversations are the reference for later milestones. They hold what real models answered to the requests of the agent, and they answer the agent again without a model:

```bash
dotnet run --project tools/MTPR.Agent.Evaluation --configuration Release -- run --all --replay evaluation/validation/blind-1/recordings
dotnet run --project tools/MTPR.Agent.Evaluation --configuration Release -- run --all --replay evaluation/validation/blind-2/recordings
dotnet run --project tools/MTPR.Agent.Evaluation --configuration Release -- run use-knowledge fix-bug continued-task --replay evaluation/validation/blind-3/recordings/paired
dotnet run --project tools/MTPR.Agent.Evaluation --configuration Release -- run --all --replay evaluation/validation/blind-3/recordings/reference
dotnet run --project tools/MTPR.Agent.Evaluation --configuration Release -- run --all --replay evaluation/validation/conversations/recordings/first
dotnet run --project tools/MTPR.Agent.Evaluation --configuration Release -- run --all --replay evaluation/validation/conversations/recordings/second
```

With `--all` the runner replays the scenarios that the directory has a recording of, and names the others. With `--through-service` it replays them in sessions of the agent service.

On the agent of `885aeb1`, with every fix that the blind rounds led to. The first two rounds were replayed on the commit `bea6c11` and the third on `60b545f`, which have that agent. The conversations were replayed on `61749ea`, the agent of D2:

| Round | Replayed | Report |
|-------|----------|--------|
| `blind-1` | 9 of 9 runs pass | [`blind-1/replay.md`](blind-1/replay.md) |
| `blind-2` | 7 of 9 runs pass. The runs of `use-knowledge` and `fix-bug` end as failed at the third final answer in a row that the agent does not accept, which is what the agent does since that round | [`blind-2/replay.md`](blind-2/replay.md) |
| `blind-3` | 12 of 12 runs pass, each with the iterations and the model calls of the round | [`blind-3/replay.md`](blind-3/replay.md) |
| `conversations` | 4 of 4 runs pass, each with the iterations and the model calls of the round, directly and through the agent service | With [the recordings of the round](conversations/README.md#the-recordings) |

- **[`replay-reference.json`](replay-reference.json) holds this table for a program**: for every run of every round, whether it passes, how it ends, whether its task was continued, and its iterations and model calls. The third round is there as `blind-3-paired` and `blind-3-reference`, because both of its parts ran `use-knowledge`, `fix-bug` and `continued-task`, and the conversations are there as `conversations-first` and `conversations-second`, because each of their scenarios has two recordings.
- **The workflow `Replay` replays the rounds when it is started by hand**, in the Actions tab of the repository or with `gh workflow run replay.yml`, and compares every run with the reference. A run that passes, ends or is continued otherwise fails the workflow; a run that reaches its outcome after another number of iterations or model calls is a warning. The reports, results and recordings of the replayed runs are uploaded with the run of the workflow. The same comparison runs on a developer machine with `.github/scripts/replay-reference.ps1`.
- **Replay a round after a change** of the instructions, of the form of a tool call, of a workflow, of a tool or of the loop. An outcome that differs from the table shows that the agent now does something else with the answers of a real model. Whether that is intended is for the change to say; a change that alters an outcome on purpose updates the reference and the replay report of the round.
- **A replay is not strict.** A recording supplies its answers in their order, whatever the agent asks, because the output of a build differs from machine to machine. A replay in which the agent takes another way gets answers that do not fit its requests.
- **A replay cannot show what a model answers to a request that has changed.** One run of the second round was therefore made again with a responder, on the agent after the fixes; it is no blind run, and it is described with [its round](blind-2/README.md#the-run-that-confirmed-the-review). The [third round](blind-3/README.md) then asked models that never saw the agent.
- **The replays are no part of the CI of a push.** A round builds and tests the repositories of up to nine runs, which takes several minutes. The defects that the rounds showed are kept as recordings in `evaluation/regressions`, and CI runs their tests on every push.
