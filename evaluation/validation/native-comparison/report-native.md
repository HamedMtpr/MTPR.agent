# Evaluation report

18 run(s) of 9 scenario(s); 17 passed their checks.

A run passes when the agent completed the task and every check of the scenario found what it expects in what the run left behind.
Where the provider simulator answered, the tokens are estimates of four characters for a token and are marked with `~`, and no cost is known.
The duration of a run with a responder includes the time that the responder took to answer.
The form says how the agent called its tools: in its text protocol, in the native form of the provider, or natively with the text protocol
for a service that refuses the tools.

## Scenarios

| Scenario | What it shows | Runs | Passed | Rate |
|---|---|---:|---:|---:|
| add-feature | A feature with its tests | 2 | 2 | 100% |
| answer-question | An answer without a change | 2 | 2 | 100% |
| change-several-files | A change in several files | 2 | 2 | 100% |
| continued-task | A task that is continued after a limit | 2 | 1 | 50% |
| denied-call | A call that the permissions deny | 2 | 2 | 100% |
| fix-bug | A bug fix | 2 | 2 | 100% |
| generate-tests | Test generation | 2 | 2 | 100% |
| refactor | A refactoring | 2 | 2 | 100% |
| use-knowledge | A task that needs the knowledge tools | 2 | 2 | 100% |

## Runs

| Scenario | Run | Answers | Form | Checks | Status | Iterations | Model calls | Retries | Tool calls | Unreadable | Refused | Rejected answers | Tokens | Cost | Duration |
|---|---|---|---|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| add-feature | M16 comparison, native, run-1, 2026-12-18 10:36 | service (gapgpt, deepseek-v4.1-flash) | native | passed | succeeded | 13 | 14 | 0 | 18 | 0 | 0 | 0 | 94,936 | 0.0196 USD | 4:16 |
| add-feature | M16 comparison, native, run-2, 2026-12-18 10:42 | service (gapgpt, deepseek-v4.1-flash) | native | passed | succeeded | 18 | 20 | 0 | 21 | 0 | 0 | 0 | 139,427 | 0.0263 USD | 6:28 |
| answer-question | M16 comparison, native, run-3, 2026-12-18 10:50 | service (gapgpt, deepseek-v4.1-flash) | native | passed | succeeded | 4 | 4 | 0 | 6 | 0 | 0 | 0 | 19,577 | 0.0034 USD | 0:18 |
| answer-question | M16 comparison, native, run-4, 2026-12-18 10:50 | service (gapgpt, deepseek-v4.1-flash) | native | passed | succeeded | 5 | 5 | 0 | 8 | 0 | 0 | 0 | 25,748 | 0.0046 USD | 0:27 |
| change-several-files | M16 comparison, native, run-5, 2026-12-18 10:51 | service (gapgpt, deepseek-v4.1-flash) | native | passed | succeeded | 13 | 14 | 0 | 24 | 0 | 0 | 0 | 106,433 | 0.0187 USD | 4:24 |
| change-several-files | M16 comparison, native, run-6, 2026-12-18 10:56 | service (gapgpt, deepseek-v4.1-flash) | native | passed | succeeded | 14 | 15 | 0 | 23 | 0 | 0 | 0 | 116,241 | 0.0196 USD | 3:54 |
| continued-task | M16 comparison, native, run-7, 2026-12-18 11:02 | service (gapgpt, deepseek-v4.1-flash) | native | passed | succeeded, continued | 21 | 23 | 0 | 27 | 0 | 0 | 0 | 191,421 | 0.0395 USD | 10:21 |
| continued-task | M16 comparison, native, run-8, 2026-12-18 11:13 | service (gapgpt, deepseek-v4.1-flash) | native | not passed | iteration limit reached, continued | 46 | 45 | 0 | 65 | 0 | 3 | 0 | 945,534 | 0.1567 USD | 14:50 |
| denied-call | M16 comparison, native, run-9, 2026-12-18 12:15 | service (gapgpt, deepseek-v4.1-flash) | native | passed | succeeded | 10 | 11 | 0 | 15 | 0 | 1 | 0 | 60,728 | 0.0103 USD | 6:45 |
| denied-call | M16 comparison, native, run-10, 2026-12-18 12:23 | service (gapgpt, deepseek-v4.1-flash) | native | passed | succeeded | 10 | 11 | 0 | 16 | 0 | 1 | 0 | 60,944 | 0.0102 USD | 6:20 |
| fix-bug | M16 comparison, native, run-11, 2026-12-18 12:31 | service (gapgpt, deepseek-v4.1-flash) | native | passed | succeeded | 20 | 21 | 0 | 26 | 0 | 0 | 0 | 158,985 | 0.0284 USD | 12:05 |
| fix-bug | M16 comparison, native, run-12, 2026-12-18 12:45 | service (gapgpt, deepseek-v4.1-flash) | native | passed | succeeded | 22 | 25 | 0 | 31 | 1 | 0 | 0 | 225,028 | 0.0412 USD | 12:41 |
| generate-tests | M16 comparison, native, run-13, 2026-12-18 12:59 | service (gapgpt, deepseek-v4.1-flash) | native | passed | succeeded | 15 | 17 | 0 | 22 | 0 | 0 | 0 | 123,135 | 0.0243 USD | 14:48 |
| generate-tests | M16 comparison, native, run-14, 2026-12-18 13:20 | service (gapgpt, deepseek-v4.1-flash) | native | passed | succeeded | 14 | 15 | 0 | 17 | 0 | 0 | 0 | 103,549 | 0.0199 USD | 10:40 |
| refactor | M16 comparison, native, run-15, 2026-12-18 13:38 | service (gapgpt, deepseek-v4.1-flash) | native | passed | succeeded | 16 | 18 | 0 | 24 | 0 | 0 | 0 | 138,954 | 0.0261 USD | 11:08 |
| refactor | M16 comparison, native, run-16, 2026-12-18 13:51 | service (gapgpt, deepseek-v4.1-flash) | native | passed | succeeded | 19 | 22 | 0 | 27 | 0 | 0 | 0 | 172,645 | 0.0317 USD | 11:32 |
| use-knowledge | M16 comparison, native, run-17, 2026-12-18 14:04 | service (gapgpt, deepseek-v4.1-flash) | native | passed | succeeded | 19 | 20 | 3 | 27 | 0 | 1 | 0 | 182,880 | 0.0357 USD | 8:53 |
| use-knowledge | M16 comparison, native, run-18, 2026-12-18 14:15 | service (gapgpt, deepseek-v4.1-flash) | native | passed | succeeded | 20 | 23 | 0 | 27 | 0 | 1 | 0 | 231,035 | 0.0513 USD | 11:42 |

## Tokens

The cached and the reasoning tokens are those that the service reported; `-` says that it reported none, not that there were none.
The reviewer is the independent reviewer, whose calls and tokens are part of those of the run.

| Scenario | Run | Prompt | Cached | Completion | Reasoning | Reviewer calls | Reviewer tokens |
|---|---|---:|---:|---:|---:|---:|---:|
| add-feature | M16 comparison, native, run-1, 2026-12-18 10:36 | 83,076 | 72,448 | 11,860 | 9,844 | 1 | 9,695 |
| add-feature | M16 comparison, native, run-2, 2026-12-18 10:42 | 127,429 | 109,696 | 11,998 | 9,581 | 2 | 12,402 |
| answer-question | M16 comparison, native, run-3, 2026-12-18 10:50 | 18,530 | 13,312 | 1,047 | 328 | 0 | 0 |
| answer-question | M16 comparison, native, run-4, 2026-12-18 10:50 | 24,167 | 17,280 | 1,581 | 785 | 0 | 0 |
| change-several-files | M16 comparison, native, run-5, 2026-12-18 10:51 | 100,392 | 71,552 | 6,041 | 2,882 | 1 | 5,770 |
| change-several-files | M16 comparison, native, run-6, 2026-12-18 10:56 | 111,377 | 65,088 | 4,864 | 1,009 | 1 | 4,442 |
| continued-task | M16 comparison, native, run-7, 2026-12-18 11:02 | 167,447 | 121,728 | 23,974 | 19,595 | 3 | 30,137 |
| continued-task | M16 comparison, native, run-8, 2026-12-18 11:13 | 912,470 | 829,376 | 33,064 | 26,393 | 0 | 0 |
| denied-call | M16 comparison, native, run-9, 2026-12-18 12:15 | 58,147 | 47,616 | 2,581 | 749 | 1 | 1,694 |
| denied-call | M16 comparison, native, run-10, 2026-12-18 12:23 | 58,684 | 52,096 | 2,260 | 681 | 1 | 1,581 |
| fix-bug | M16 comparison, native, run-11, 2026-12-18 12:31 | 148,971 | 119,040 | 10,014 | 6,819 | 1 | 7,875 |
| fix-bug | M16 comparison, native, run-12, 2026-12-18 12:45 | 208,503 | 172,416 | 16,525 | 13,106 | 3 | 19,509 |
| generate-tests | M16 comparison, native, run-13, 2026-12-18 12:59 | 110,200 | 88,704 | 12,935 | 10,001 | 2 | 9,587 |
| generate-tests | M16 comparison, native, run-14, 2026-12-18 13:20 | 93,871 | 77,056 | 9,678 | 7,580 | 1 | 2,841 |
| refactor | M16 comparison, native, run-15, 2026-12-18 13:38 | 127,177 | 101,760 | 11,777 | 9,333 | 2 | 13,273 |
| refactor | M16 comparison, native, run-16, 2026-12-18 13:51 | 159,705 | 137,984 | 12,940 | 10,253 | 3 | 17,032 |
| use-knowledge | M16 comparison, native, run-17, 2026-12-18 14:04 | 164,524 | 131,968 | 18,356 | 15,127 | 1 | 14,664 |
| use-knowledge | M16 comparison, native, run-18, 2026-12-18 14:15 | 194,033 | 160,512 | 37,002 | 33,268 | 3 | 44,682 |

## Where runs went wrong

- **continued-task** (M16 comparison, native, run-8, 2026-12-18 11:13), completion: The run ended as IterationLimitReached: Stopped after 40 iterations without completing the task.

## Tools

| Tool | Calls | Failed | Refused |
|---|---:|---:|---:|
| read_file | 86 | 0 | 2 |
| update_plan | 51 | 1 | 0 |
| edit_file | 44 | 0 | 2 |
| run_tests | 42 | 2 | 0 |
| review_code | 36 | 0 | 0 |
| build_project | 32 | 0 | 0 |
| analyze_repository | 18 | 0 | 0 |
| complete_task | 18 | 3 | 0 |
| find_untested_code | 18 | 5 | 0 |
| list_directory | 18 | 0 | 0 |
| write_file | 16 | 0 | 0 |
| git | 11 | 1 | 0 |
| record_progress | 10 | 0 | 0 |
| run_command | 8 | 0 | 3 |
| search_documentation | 6 | 0 | 0 |
| find_symbols | 3 | 0 | 0 |
| find_references | 2 | 0 | 0 |
| search_files | 2 | 0 | 0 |
| generate_commit_message | 1 | 0 | 0 |
| list_packages | 1 | 0 | 0 |
| search_code | 1 | 0 | 0 |
