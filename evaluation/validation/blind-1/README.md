# Validation round blind-1

The first validation of the agent with a real model that answered blind. Every scenario of the set ran once, and every run passed its checks.

| | |
|---|---|
| Date | 2026-12-11, from 00:13 to 01:37 UTC |
| Agent | The commit `ff7216e` of this repository, on Windows |
| Responder | An assistant in a conversation of its own, without a project and without this repository. It got the instructions for a blind responder of the [operations guide](../../../docs/operations/m14_live_model_validation.md#a-blind-responder) and answered all 80 requests |
| Model | Fable 5.2 MAX, as the developer selected it for the assistant. The results name it `fabale5.2-max`, which is how the option `--model` was typed |
| Provider | `gapgpt`: the provider of the agent whose calls the provider simulator answered. No service was called |
| Label | `blind-1` |
| Outcome | 9 of 9 runs passed. 70 iterations, 80 model calls and 261 tool calls. No tool call was unreadable, and no answer was rejected |

## The files

| Path | Content |
|------|---------|
| `report.md` | The report of the runs, as the command `run` wrote it |
| `results/<scenario>.json` | The result of every run: its checks, its status, its final answer and what it used |
| `recordings/<scenario>.json` | The model calls of every run as a recording of the provider simulator: every request of the agent and every answer of the model |
| `responder-note.md` | What the responder said when the simulator stopped |
| `replay.md` | The report of the recordings, replayed on the agent after the fixes of both rounds |

The name of the user and the name of the machine are replaced in every file by `user` and `MACHINE`. Nothing else is changed.

## How blind the responder was

The responder read the requests of the agent and nothing else of this repository. The requests themselves told it more than a task:

- The run of a scenario had the name of the scenario, and the responder was shown that name with every request.
- The workspace lay in a directory with the name of the scenario, below directories named `Evaluation` and `validation`, and that path is part of what the tools of the agent return.
- The first commit of every workspace was "The scenario as the agent finds it", by an author named "Evaluation".

A model that reads `denied-call` or `continued-task` knows what its run is about to show. The runs of this round are therefore evidence that the agent and a real model understand each other: the instructions, the form of a tool call, the workflows and the completion rules. They are weaker evidence of how a model behaves when it does not know what is being looked at, most of all in the scenario `denied-call`.

Since this round, a run that a model reads is numbered, its workspace starts with a commit like that of any repository, and its task has an identifier that says nothing.

## Replaying the round

The recordings answer the agent again, in the order of their answers, without a model:

```bash
dotnet run --project tools/MTPR.Agent.Evaluation --configuration Release -- run --all --replay evaluation/validation/blind-1/recordings
```

On the commit `e195f88`, after the fixes that the round led to, this replay passed all nine scenarios. It passed all nine again on the commit `885aeb1`, after the fixes of the [second round](../blind-2/README.md), and `replay.md` is the report of that replay.

What the round showed and what was changed after it is described in the [operations guide](../../../docs/operations/m14_live_model_validation.md#what-the-validation-showed).
