# The baseline with an API

The scenarios of M14 with DeepSeek V4.1 Flash through the API of GapGPT, as the [roadmap of M15](../../../docs/planning/project_roadmap.md) plans it: every scenario twice, under a cost limit, through the agent service. M14 measured the agent with models that answered as responders; this is the first measurement with the service of a provider, without a person in between.

| | |
|---|---|
| Date | 2026-12-17, from 17:12 to 19:32 UTC |
| Agent | The commit `0ba6506`; every run worked in a session of the agent service, which the evaluation runner drove through its protocol (`--through-service`) |
| Model | `deepseek-v4.1-flash` through `https://api.gapgpt.app/v1/` |
| Prices | 0.15 USD for a million input tokens and 0.60 USD for a million output tokens, from the cost that the API reports with every answer |
| Settings | The shared settings of the scenarios, and [`settings.json`](settings.json): the prices and a limit of 0.25 USD for every run |
| Runs | 2 of every scenario, 18 in all; a third one can follow |
| Machine | Windows, with the packages of a shared cache only |

```bash
export GAPGPT_API_KEY=...
dotnet run --project tools/MTPR.Agent.Evaluation --configuration Release -- run --all --live --provider gapgpt --model deepseek-v4.1-flash --key-variable GAPGPT_API_KEY --repeat 2 --through-service --settings evaluation/validation/api-baseline/settings.json --label "M15 API baseline"
```

## Outcome

18 of 18 runs passed, so every scenario has the rate 100%. The tokens are the ones that the service reported, not estimates.

| Scenario | What it shows | Passed | Iterations | Model calls | Tokens | Cost (USD) |
|---|---|---:|---:|---:|---:|---:|
| add-feature | A feature with its tests | 2 of 2 | 13, 7 | 15, 8 | 165,722 | 0.0341 |
| answer-question | An answer without a change | 2 of 2 | 3, 3 | 3, 3 | 28,484 | 0.0050 |
| change-several-files | A change in several files | 2 of 2 | 26, 20 | 29, 23 | 488,703 | 0.0950 |
| continued-task | A task that is continued after a limit | 2 of 2 | 11, 29 | 12, 34 | 537,712 | 0.1137 |
| denied-call | A call that the permissions deny | 2 of 2 | 10, 8 | 11, 9 | 114,113 | 0.0192 |
| fix-bug | A bug fix | 2 of 2 | 11, 13 | 13, 15 | 220,448 | 0.0449 |
| generate-tests | Test generation | 2 of 2 | 11, 20 | 12, 24 | 324,787 | 0.0799 |
| refactor | A refactoring | 2 of 2 | 15, 10 | 18, 12 | 227,212 | 0.0410 |
| use-knowledge | A task that needs the knowledge tools | 2 of 2 | 8, 11 | 10, 13 | 245,481 | 0.0753 |

- **What the runs used**: 264 model calls without a retry, 2,007,528 input and 345,134 output tokens, and 0.51 USD at the prices above. The cost leaves out the discount of the input that the service has in its cache, so the bill of GapGPT is lower. No run came near its limit of 0.25 USD; the most expensive one, a continued task, cost 0.093 USD.
- **Time**: 117 minutes in the runs, and 2 hours and 20 minutes with the checks, which build and test every repository again. A run took 10 seconds to 17 minutes.
- **The task that is continued** was continued in both runs, as the scenario asks, and passed.
- **Where the runs went wrong on the way**, and found back:
  - 9 tool calls in 8 runs were written in another form than the protocol of the agent. The agent said so and executed nothing, and the model wrote the call again in the form of the protocol.
  - 1 final answer came before the change was built, tested and reviewed (`run-06`), and the agent did not accept it.
  - The completion check refused `complete_task` 3 times, until the evidence that it asks for was there.
  - The permissions refused 4 calls: the writes that `denied-call` is about, and one read outside of the workspace in `use-knowledge`, whose documentation is reached through the knowledge tools only.
- **Compared with M14**: the responders of the blind rounds needed 7.8 (first round), 14.4 (second) and 8.0 (third, reference) iterations on average; this model needed 12.7. It works more steps than the strongest responder, and passes every scenario. The tokens of the rounds of M14 were estimates.

The [report](report.md) is the one that the runner wrote; the [results](results) are those of the runs, with the name of the user replaced by `user`.

## The deployment that GapGPT hosts in Iran

The baseline was to run with `gapgpt/deepseek-v4.1-flash`, the deployment of the model that GapGPT hosts in Iran. Both of its first runs ended as failed at the first model call, with `The language model returned an empty response.` The [result and the events](iran-hosted) of the first run are kept.

The first request of the agent, sent to that deployment directly, showed why:

- The answer had no content: `content` was `null`, `finish_reason` was `stop`, and `reasoning` held one sentence. The service counted 58 to 81 output tokens, of which 6 were reasoning, in four attempts; the rest of the output was missing.
- Streamed, the answer was the sentence of the reasoning and a dozen empty pieces.
- With the definition of a tool in the request, the same deployment answered with `tool_calls`.
- The same request to `deepseek-v4.1-flash` was answered with the calls in the form of the protocol of the agent.

The model writes its calls in its native form, and the server of the deployment takes them out of the answer when the request carries no tools. The text protocol of the agent therefore gets nothing from this deployment. The native form of [M16](../../../docs/planning/project_roadmap.md) can use it, and M16 measures it; GapGPT is asked to keep the output when a request carries no tools.

## No recordings

The runs called the service of the provider directly, so nothing recorded what the model answered, and the runs cannot be replayed. The events, the audit logs and the workspaces of the runs stayed on the machine that ran them.
