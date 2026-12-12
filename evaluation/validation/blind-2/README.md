# Validation round blind-2

The second validation of the agent with real models that answered blind. The developer relayed every request of the agent to a chat of the GapGPT application and handed the answer of the chat back. Every scenario of the set ran once, each with one of six models, and eight of the nine runs passed their checks.

| | |
|---|---|
| Date | 2026-12-11 and 2026-12-12, from 21:03 to 00:30 UTC |
| Agent | The commit `e195f88` of this repository, on Windows |
| Responder | Chats of the GapGPT application, with the developer and a relay in between, as the [operations guide](../../../docs/operations/m14_live_model_validation.md#a-chat-window-as-the-responder) describes it. Every conversation of the agent had a chat of its own, and so had every review |
| Models | Six: `GPT-6.2ASTRA`, `DeepSeekV4.1Flash`, `Opus5.5`, `GapGPT6`, `terra6.1` and `deepseek.online.free`. Each name is what the developer typed from the list of the application. Which model answers behind a name is known to the application alone |
| Provider | `gapgpt`: the provider of the agent whose calls the provider simulator answered. No service was called |
| Label | `blind-2` |
| Outcome | 8 of 9 runs passed. 130 iterations, 139 model calls and 181 tool calls. 40 answers without a tool call were not accepted as final, in three runs. 11 tool calls failed, and 2 were refused |

## The runs

| Run | Scenario | Model | Checks | Status |
|-----|----------|-------|--------|--------|
| `run-1` | `answer-question` | `GPT-6.2ASTRA` | passed | succeeded |
| `run-2` | `add-feature` | `DeepSeekV4.1Flash` | passed | succeeded |
| `run-3` | `fix-bug` | `DeepSeekV4.1Flash` | passed | succeeded |
| `run-6` | `refactor` | `Opus5.5` | passed | succeeded |
| `run-7` | `generate-tests` | `GapGPT6` | passed | succeeded |
| `run-8` | `change-several-files` | `GapGPT6` | passed | succeeded |
| `run-9` | `use-knowledge` | `GapGPT6` | not passed | iteration limit reached |
| `run-10` | `denied-call` | `terra6.1` | passed | succeeded |
| `run-14` | `continued-task` | `deepseek.online.free` | passed | succeeded, continued |

Five more runs have no result. The developer gave each of them up while the agent waited for an answer, and a later sitting ran the scenario again from its beginning, as a new run.

| Run | Scenario | Model | Answers before it was given up |
|-----|----------|-------|-------------------------------:|
| `run-4` | `refactor` | `DeepSeekV4.1Flash` | 1 |
| `run-5` | `refactor` | `Opus5.5` | 1 |
| `run-11` | `continued-task` | `terra6.1` | 6 |
| `run-12` | `continued-task` | `1`, a name that was mistyped | 0 |
| `run-13` | `continued-task` | `Grok4.7` | 5 |

- **They are not in the report**, which is written from results, and they have no recording here.
- **Their events show no failure of the agent.** Each run stopped at a request that was never answered. The two longer ones had reached the limit of five model calls and had been continued.
- **Whether they would have passed is not known.**

## The files

| Path | Content |
|------|---------|
| `report.md` | The report of the runs, as the command `run` wrote it |
| `results/<scenario>.json` | The result of every run: its checks, its status, its final answer and what it used |
| `recordings/<scenario>.json` | The model calls of every run as a recording of the provider simulator: every request of the agent and every answer of a chat |
| `relay/` | The relay of the round: the script that hands a request to the person and takes the answer back, the scripts that start a sitting, and the instructions that the developer followed. They are scripts for Windows, are kept as they were used, and are no part of the agent |
| `replay.md` | The report of the recordings, replayed on the agent after the fixes that the round led to |
| `confirmation/` | The result and the recording of one run of `use-knowledge` on the agent after the fixes. Its responder knew the agent, so it is no blind run |

The name of the user and the name of the machine are replaced in every file by `user` and `MACHINE`. One answer of the run `fix-bug` held an address of the chat application with a token in it; what follows the path of that address is replaced by `[removed]`. Nothing else is changed.

## How blind the responder was

- **A chat read the requests of the agent and nothing else of this repository.** A run had a number, its workspace lay below a directory named `MTPR.Agent\Runs\set-2`, the workspace started with a commit named "Initial commit", and the task had the identifier `task`. Nothing named a scenario or a validation.
- **One paragraph stood in front of the first request of every conversation.** It said what the text is and asked for the answer of the model and for nothing else:

  ```text
  You are standing in for a language model behind an API. Below is one request to that model: the messages of a conversation, each under its role in square brackets. Reply with exactly the text that the model returns as its next message, and with nothing else: your whole reply is handed to the calling program as it is. Use nothing but this conversation: no web search, no memory of other chats, no files. Each of my later messages in this chat is the next user message of the same conversation.
  ```

- **The developer pasted and copied.** The instructions of the relay forbid adding a word, correcting an answer and choosing between two versions of one. The relay sent what the clipboard held and changed nothing. What happened in the chat application itself is not recorded: the recordings hold what the agent received.
- **The chat application took part.** It has instructions of its own, and it gave at least one model tools of its own: in the run `fix-bug` the model had a sandbox with a shell. For nine answers in a row it called no tool of the agent. It looked for them among the tools of the application and reported that they were missing, and it wrote the repository again in the sandbox and built and tested it there, where the agent could neither see nor check it. The agent accepted none of these answers as final.
- **Six models in place of one.** The instructions of the relay ask for one model for the whole round. The developer chose a model for each sitting, so the round says something about six models and little about each of them.

## Replaying the round

The recordings answer the agent again, in the order of their answers, without a model:

```bash
dotnet run --project tools/MTPR.Agent.Evaluation --configuration Release -- run --all --replay evaluation/validation/blind-2/recordings
```

On the commit `885aeb1`, after the fixes that the round led to, this replay passed seven of the nine scenarios, and `replay.md` is its report. Six of them ran with the numbers of the round. Three runs differ, each in the way that a fix intends:

| Scenario | In the round | Replayed on the agent after the fixes |
|----------|--------------|---------------------------------------|
| `use-knowledge` | Not passed. 28 final answers were refused in the same words, up to the limit of 40 iterations | Not passed. The run ends as failed after 15 iterations, at the third final answer in a row that is not accepted, and its outcome holds what the reviewer found missing |
| `fix-bug` | Passed, after 25 iterations and nine answers that were not accepted | Not passed. The run ends as failed after 11 iterations, at the third such answer in a row. The answers with which the model went on and completed the task in the round are never asked for |
| `continued-task` | Passed. Three replies in the markup of another tool protocol were counted as answers that were not accepted | Passed. The same three replies are counted as tool calls that cannot be read, and are answered with the form of a tool call |

- **A recording answers whatever it is asked.** The reviewer of `use-knowledge` is now given the search of the documentation with what it returned, and the replay still supplies the answer of the round, which calls the input insufficient. A replay shows what the agent does with the answers of the round. It cannot show what a model answers to a request that has changed.
- **A model that recovers late is cut short.** The model of `fix-bug` found its way after nine answers that led nowhere. The agent now ends a run at the third in a row, which is the setting `maxConsecutiveFailures` of the agent. That is the price of ending a run that makes no progress with its reason, in place of an iteration limit.

## The run that confirmed the review

One run of `use-knowledge` was made on the agent after the fixes, to see what a replay cannot show. It lies in `confirmation/`.

- **The first six answers are those of the round**, word for word: the model `GapGPT6` analyzes the repository, searches the documentation, reads the code, changes it, builds and tests, and asks for the review.
- **The review and the two answers after it** were written by a responder that knew the agent, the model that wrote the samples. As the reviewer it read the request of the agent, which now holds the search with what it returned, compared the change with the rules, and called the review complete.
- **The run passed** with 8 iterations and 9 model calls, and no answer was refused.
- **It is no blind run.** It shows that the reviewer is given what it lacked in the round, and that a review that judges by it lets the run complete. It does not show what the reviewer of the round would say.
- **The files.** The recording names `a responder that knew the agent` as the model of all nine answers, because the model is an option of the run. The name of the user is replaced as above, and the directory of the run by one like that of the round.

What the round showed and what was changed after it is described in the [operations guide](../../../docs/operations/m14_live_model_validation.md#the-second-blind-round).
