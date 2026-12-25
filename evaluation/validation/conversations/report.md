# Evaluation report

6 run(s) of 2 scenario(s); 6 passed their checks.
The runs cost 0.2754 USD: 0.0459 USD for every run that passed.

A run passes when the agent completed the task and every check of the scenario found what it expects in what the run left behind.
A false success is a run that ended as succeeded and did not pass its checks.
Where the provider simulator answered, the tokens are estimates of four characters for a token and are marked with `~`, and no cost is known.
The duration of a run with a responder includes the time that the responder took to answer.
The form says how the agent called its tools: in its text protocol, in the native form of the provider, or natively with the text protocol
for a service that refuses the tools. A workflow did the routine of a scenario without a model, and its form is `none`.

## Scenarios

| Scenario | What it shows | Runs | Passed | Rate | False successes |
|---|---|---:|---:|---:|---:|
| conversation-changes | A conversation that changes the code twice | 4 | 4 | 100% | 0 |
| conversation-questions | A conversation of questions | 2 | 2 | 100% | 0 |

## Runs

| Scenario | Run | Answers | Form | Checks | Status | Iterations | Model calls | Retries | Tool calls | Unreadable | Refused | Rejected answers | Tokens | Cost | Duration |
|---|---|---|---|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| conversation-changes | D2 conversations, run-3, 2026-12-25 16:29 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 26 | 29 | 0 | 39 | 1 | 0 | 0 | 241,712 | 0.0514 USD | 10:38 |
| conversation-changes | D2 conversations, run-4, 2026-12-25 16:40 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 29 | 33 | 0 | 43 | 1 | 0 | 0 | 306,957 | 0.0711 USD | 14:03 |
| conversation-changes | D2 conversations, run-5, 2026-12-25 17:30 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 30 | 34 | 0 | 43 | 3 | 0 | 0 | 403,603 | 0.102 USD | 18:30 |
| conversation-changes | D2 conversations, run-6, 2026-12-25 17:50 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 22 | 24 | 0 | 31 | 0 | 0 | 0 | 193,250 | 0.0396 USD | 7:37 |
| conversation-questions | D2 conversations, run-1, 2026-12-25 16:27 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 7 | 7 | 0 | 8 | 0 | 0 | 0 | 27,916 | 0.005 USD | 0:28 |
| conversation-questions | D2 conversations, run-2, 2026-12-25 16:28 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 8 | 8 | 0 | 12 | 0 | 0 | 0 | 35,023 | 0.0064 USD | 0:34 |

## Tokens

The cached and the reasoning tokens are those that the service reported; `-` says that it reported none, not that there were none.
The reviewer is the independent reviewer, whose calls and tokens are part of those of the run.

| Scenario | Run | Prompt | Cached | Completion | Reasoning | Reviewer calls | Reviewer tokens |
|---|---|---:|---:|---:|---:|---:|---:|
| conversation-changes | D2 conversations, run-3, 2026-12-25 16:29 | 208,124 | 180,608 | 33,588 | 27,915 | 3 | 37,322 |
| conversation-changes | D2 conversations, run-4, 2026-12-25 16:40 | 251,250 | 215,168 | 55,707 | 50,045 | 4 | 59,658 |
| conversation-changes | D2 conversations, run-5, 2026-12-25 17:30 | 311,454 | 267,392 | 92,149 | 85,394 | 4 | 98,119 |
| conversation-changes | D2 conversations, run-6, 2026-12-25 17:50 | 169,704 | 149,248 | 23,546 | 19,288 | 2 | 24,702 |
| conversation-questions | D2 conversations, run-1, 2026-12-25 16:27 | 26,117 | 20,096 | 1,799 | 649 | 0 | 0 |
| conversation-questions | D2 conversations, run-2, 2026-12-25 16:28 | 32,526 | 28,160 | 2,497 | 916 | 0 | 0 |

## Verification

A round of verification builds, runs every test and reviews one state of the code, with the single tools or in one call of `verify_change`,
and ends with its review. It counts when the review followed a build that passed and a run of every test that passed; a review without them is no round.
Its model calls are the model calls of the agent in which its calls were made; those of the reviewer are not among them.

| Scenario | Run | verify_change | Rounds | Model calls | Per round |
|---|---|---:|---:|---:|---:|
| conversation-changes | D2 conversations, run-3, 2026-12-25 16:29 | 0 | 3 | 9 | 3.0 |
| conversation-changes | D2 conversations, run-4, 2026-12-25 16:40 | 0 | 4 | 9 | 2.3 |
| conversation-changes | D2 conversations, run-5, 2026-12-25 17:30 | 0 | 2 | 6 | 3.0 |
| conversation-changes | D2 conversations, run-6, 2026-12-25 17:50 | 0 | 2 | 6 | 3.0 |
| conversation-questions | D2 conversations, run-1, 2026-12-25 16:27 | 0 | 0 | 0 | - |
| conversation-questions | D2 conversations, run-2, 2026-12-25 16:28 | 0 | 0 | 0 | - |

11 round(s) of verification took 30 model call(s) of the agent: 2.7 for a round.

## Where runs went wrong

Every run passed its checks.

## Tools

| Tool | Calls | Failed | Refused |
|---|---:|---:|---:|
| read_file | 52 | 0 | 0 |
| edit_file | 25 | 0 | 0 |
| update_plan | 23 | 0 | 0 |
| run_tests | 14 | 1 | 0 |
| build_project | 13 | 1 | 0 |
| review_code | 13 | 0 | 0 |
| search_files | 10 | 1 | 0 |
| complete_task | 9 | 1 | 0 |
| list_directory | 9 | 0 | 0 |
| record_progress | 4 | 0 | 0 |
| analyze_repository | 3 | 0 | 0 |
| find_untested_code | 1 | 0 | 0 |
