# Evaluation report

5 run(s) of 1 scenario(s); 5 passed their checks.
The runs cost 0.0355 USD: 0.0071 USD for every run that passed.

A run passes when the agent completed the task and every check of the scenario found what it expects in what the run left behind.
A false success is a run that ended as succeeded and did not pass its checks.
Where the provider simulator answered, the tokens are estimates of four characters for a token and are marked with `~`, and no cost is known.
The duration of a run with a responder includes the time that the responder took to answer.
The form says how the agent called its tools: in its text protocol, in the native form of the provider, or natively with the text protocol
for a service that refuses the tools. A workflow did the routine of a scenario without a model, and its form is `none`.

## Scenarios

| Scenario | What it shows | Runs | Passed | Rate | False successes |
|---|---|---:|---:|---:|---:|
| verify-modules | A routine check of two modules | 5 | 5 | 100% | 0 |

## Runs

| Scenario | Run | Answers | Form | Checks | Status | Iterations | Model calls | Retries | Tool calls | Unreadable | Refused | Rejected answers | Tokens | Cost | Duration |
|---|---|---|---|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| verify-modules | M17 routine, agent, run-1, 2026-12-19 19:29 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 7 | 7 | 0 | 12 | 0 | 0 | 0 | 43,310 | 0.0071 USD | 4:29 |
| verify-modules | M17 routine, agent, run-2, 2026-12-19 19:34 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 7 | 7 | 0 | 11 | 0 | 0 | 0 | 43,235 | 0.0072 USD | 3:44 |
| verify-modules | M17 routine, agent, run-3, 2026-12-19 19:38 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 8 | 8 | 0 | 13 | 0 | 0 | 0 | 53,067 | 0.0092 USD | 3:56 |
| verify-modules | M17 routine, agent, run-4, 2026-12-19 19:42 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 7 | 7 | 0 | 11 | 0 | 0 | 0 | 43,808 | 0.0075 USD | 3:24 |
| verify-modules | M17 routine, agent, run-5, 2026-12-19 19:45 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 4 | 4 | 0 | 11 | 0 | 0 | 0 | 23,709 | 0.0045 USD | 3:30 |

## Tokens

The cached and the reasoning tokens are those that the service reported; `-` says that it reported none, not that there were none.
The reviewer is the independent reviewer, whose calls and tokens are part of those of the run.

| Scenario | Run | Prompt | Cached | Completion | Reasoning | Reviewer calls | Reviewer tokens |
|---|---|---:|---:|---:|---:|---:|---:|
| verify-modules | M17 routine, agent, run-1, 2026-12-19 19:29 | 41,991 | 36,480 | 1,319 | 491 | 0 | 0 |
| verify-modules | M17 routine, agent, run-2, 2026-12-19 19:34 | 41,670 | 38,016 | 1,565 | 715 | 0 | 0 |
| verify-modules | M17 routine, agent, run-3, 2026-12-19 19:38 | 50,287 | 46,208 | 2,780 | 1,796 | 0 | 0 |
| verify-modules | M17 routine, agent, run-4, 2026-12-19 19:42 | 41,699 | 38,016 | 2,109 | 1,123 | 0 | 0 |
| verify-modules | M17 routine, agent, run-5, 2026-12-19 19:45 | 21,569 | 18,176 | 2,140 | 1,216 | 0 | 0 |

## Verification

A round of verification builds, runs every test and reviews one state of the code, with the single tools or in one call of `verify_change`,
and ends with its review. It counts when the review followed a build that passed and a run of every test that passed; a review without them is no round.
Its model calls are the model calls of the agent in which its calls were made; those of the reviewer are not among them.

| Scenario | Run | verify_change | Rounds | Model calls | Per round |
|---|---|---:|---:|---:|---:|
| verify-modules | M17 routine, agent, run-1, 2026-12-19 19:29 | 0 | 0 | 0 | - |
| verify-modules | M17 routine, agent, run-2, 2026-12-19 19:34 | 0 | 0 | 0 | - |
| verify-modules | M17 routine, agent, run-3, 2026-12-19 19:38 | 0 | 0 | 0 | - |
| verify-modules | M17 routine, agent, run-4, 2026-12-19 19:42 | 0 | 0 | 0 | - |
| verify-modules | M17 routine, agent, run-5, 2026-12-19 19:45 | 0 | 0 | 0 | - |

No run completed a round of verification.

## Where runs went wrong

Every run passed its checks.

## Tools

| Tool | Calls | Failed | Refused |
|---|---:|---:|---:|
| read_file | 24 | 0 | 0 |
| run_tests | 11 | 6 | 0 |
| build_project | 10 | 0 | 0 |
| list_directory | 7 | 0 | 0 |
| analyze_repository | 5 | 0 | 0 |
| search_files | 1 | 0 | 0 |
