# The conversations of D2

Two scenarios of [D2](../../../docs/planning/project_roadmap.md) with DeepSeek V4.1 Flash through the API of GapGPT: conversations of three messages, each in one session of the agent service. The rounds before measured single tasks. This is the first measurement of what a model makes of a message that goes on with the ones before, and the first round with the service of a provider whose model calls are recorded, so that its conversations replay without a model.

| | |
|---|---|
| Date | 2026-12-25, from 16:27 to 17:59 UTC, in three commands |
| Agent | The commit `88263fa` for the runs 1 to 4, and `4639714` for the runs 5 and 6, whose instructions name the language of an answer. Every run worked in a session of the agent service, which the evaluation runner drove through its protocol (`--through-service`) |
| Model | `deepseek-v4.1-flash` through `https://api.gapgpt.app/v1/` |
| Prices | 0.15 USD for a million input tokens and 0.60 USD for a million output tokens |
| Settings | The shared settings of the scenarios, and [`settings.json`](settings.json): the prices and a limit of 0.15 USD for every message. The round had a limit of 1 USD |
| Runs | 2 of `conversation-questions` and 4 of `conversation-changes` |
| Machine | Windows, with the packages of a shared cache only |

```bash
export GAPGPT_API_KEY=...
dotnet run --project tools/MTPR.Agent.Evaluation --configuration Release -- run conversation-questions conversation-changes --live --provider gapgpt --model deepseek-v4.1-flash --key-variable GAPGPT_API_KEY --repeat 2 --through-service --settings evaluation/validation/conversations/settings.json --label "D2 conversations"
dotnet run --project tools/MTPR.Agent.Evaluation --configuration Release -- run conversation-changes --live --provider gapgpt --model deepseek-v4.1-flash --key-variable GAPGPT_API_KEY --through-service --settings evaluation/validation/conversations/settings.json --label "D2 conversations"
```

The second command ran twice.

## Outcome

6 of 6 runs passed. The tokens are the ones that the service reported, not estimates.

| Scenario | What it shows | Passed | Iterations | Model calls | Tokens | Cost (USD) |
|---|---|---:|---:|---:|---:|---:|
| conversation-questions | A conversation of questions, in the read-only mode | 2 of 2 | 7, 8 | 7, 8 | 62,939 | 0.0114 |
| conversation-changes | A conversation that changes the code twice | 4 of 4 | 26, 29, 30, 22 | 29, 33, 34, 24 | 1,145,522 | 0.2641 |

The model calls and the cost of every message:

| Run | First message | Second message | Third message |
|---|---:|---:|---:|
| 1, conversation-questions | 4, 0.0024 USD | 1, 0.0010 USD | 2, 0.0016 USD |
| 2, conversation-questions | 5, 0.0034 USD | 1, 0.0011 USD | 2, 0.0019 USD |
| 3, conversation-changes | 3, 0.0018 USD | 13, 0.0190 USD | 13, 0.0306 USD |
| 4, conversation-changes | 6, 0.0036 USD | 15, 0.0316 USD | 12, 0.0359 USD |
| 5, conversation-changes | 3, 0.0019 USD | 9, 0.0206 USD | 22, 0.0795 USD |
| 6, conversation-changes | 3, 0.0019 USD | 9, 0.0099 USD | 12, 0.0277 USD |

- **A message goes on with the ones before.** "And for 5 kilograms?" names neither the method nor the zone. Both runs answered it with the right amount after one model call and without reading a file again. The third message of `conversation-changes` says that the limit of one zone is lower, and nothing else: every run changed the limit that the second message had asked for, and kept that of the other zones.
- **What the runs used**: 135 model calls without a retry, of which 13 were those of the reviewer, 999,175 input and 209,286 output tokens, and 0.28 USD at the prices above. The service had 86% of the input in its cache, because within a message every request begins with the one before it. The cost leaves out the discount for it, so the bill of GapGPT is lower. The most expensive message cost 0.080 USD, and its limit is 0.15 USD.
- **Time**: 52 minutes in the runs. A conversation of questions took half a minute, and one that changes the code 8 to 19 minutes, most of it builds, tests and reviews.
- **No question to a person.** The scenarios approve what the permissions leave to the user, and no run asked.

## Where the runs went wrong on the way

- **An answer in another language.** In `run-03` the model answered both messages that changed the code in Chinese, although they were written in English. Its instructions asked for the language of the user, and nothing in a long conversation says which one that is. They ask for the language of the message now. The third message of the scenario, which was in English, is in Persian since then, and the scenario checks that the answer to an English message is in English and the answer to a Persian message in Persian. The runs 5 and 6 passed these checks. One word in the Persian answer of `run-06` is Chinese nevertheless.
- **A call that was dropped without a word.** The model sometimes writes a call in the markup of its own protocol instead of the form of the agent. A reply that held nothing else was refused, 5 times in the runs 3 to 5, and the model wrote the call again. Two replies held such a call beside calls that the agent reads, in `run-02` and `run-03`: the agent executed the others, told nobody about this one, and showed its markup as the words of the model. The agent tells the model since then which call was not executed. Neither outcome depended on it: in `run-03` the model wrote the call again in its next reply by itself, and in `run-02` it did not need the search.
- **On the way to a change**: one build failed, because the model named a directory instead of a project, and one run of the tests, because the model expected a wrong amount in a test of its own. One search named nothing to search for, and `complete_task` was refused once, because nothing had been built since the last change. The agent went on in every case.

## The recordings

[`recordings/first`](recordings/first) holds the runs 1 and 5, and [`recordings/second`](recordings/second) the runs 2 and 6: both scenarios as they are now, twice. The recordings of the runs 3 and 4 are not kept, because the scenario asks its third question in other words since then.

```bash
dotnet run --project tools/MTPR.Agent.Evaluation --configuration Release -- run conversation-questions conversation-changes --replay evaluation/validation/conversations/recordings/first
dotnet run --project tools/MTPR.Agent.Evaluation --configuration Release -- run conversation-questions conversation-changes --replay evaluation/validation/conversations/recordings/second
```

Both directories replay with the outcomes of the round, directly and through the agent service (`--through-service`): every scenario passes after the same iterations and model calls. The agent of the replays is that of the commit `61749ea`, which tells the model about a call that it did not execute, so the replay of `run-02` counts one unreadable call where the run counted none. [`replay-reference.json`](../replay-reference.json) expects these outcomes under the names `conversations-first` and `conversations-second`, and the workflow Replay runs them with the rounds before.

The [report](report.md) is the one that the runner wrote, and the [results](results) are those of the runs. The name of the user and the name of the machine are replaced.

## What the round does not show

- It measured one model in the text protocol, twice for every scenario as it is now. How another model works with a conversation is not known.
- The conversations have three messages. Their largest request had 68,000 characters, so none reached the limit of 100,000, at which the agent leaves out what is oldest, and none changed its model on the way. Tests of the agent cover both.
- Nobody answered a request for approval in these runs. What a person sees and decides is covered by the tests of the application, not by this round.
