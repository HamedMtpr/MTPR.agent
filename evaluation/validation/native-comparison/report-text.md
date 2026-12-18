# Evaluation report

18 run(s) of 9 scenario(s); 18 passed their checks.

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
| continued-task | A task that is continued after a limit | 2 | 2 | 100% |
| denied-call | A call that the permissions deny | 2 | 2 | 100% |
| fix-bug | A bug fix | 2 | 2 | 100% |
| generate-tests | Test generation | 2 | 2 | 100% |
| refactor | A refactoring | 2 | 2 | 100% |
| use-knowledge | A task that needs the knowledge tools | 2 | 2 | 100% |

## Runs

| Scenario | Run | Answers | Form | Checks | Status | Iterations | Model calls | Retries | Tool calls | Unreadable | Refused | Rejected answers | Tokens | Cost | Duration |
|---|---|---|---|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| add-feature | M16 comparison, text, run-1, 2026-12-18 10:36 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 10 | 11 | 0 | 15 | 1 | 0 | 0 | 73,912 | 0.015 USD | 4:02 |
| add-feature | M16 comparison, text, run-2, 2026-12-18 10:42 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 8 | 9 | 0 | 17 | 0 | 0 | 0 | 55,405 | 0.0103 USD | 3:38 |
| answer-question | M16 comparison, text, run-3, 2026-12-18 10:47 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 4 | 4 | 0 | 7 | 0 | 0 | 0 | 18,083 | 0.0031 USD | 0:13 |
| answer-question | M16 comparison, text, run-4, 2026-12-18 10:47 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 3 | 3 | 0 | 5 | 0 | 0 | 0 | 13,518 | 0.0023 USD | 0:10 |
| change-several-files | M16 comparison, text, run-5, 2026-12-18 10:48 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 8 | 9 | 0 | 22 | 0 | 0 | 0 | 67,279 | 0.0131 USD | 4:14 |
| change-several-files | M16 comparison, text, run-6, 2026-12-18 10:53 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 14 | 15 | 0 | 28 | 0 | 0 | 0 | 121,183 | 0.0207 USD | 6:33 |
| continued-task | M16 comparison, text, run-7, 2026-12-18 11:02 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded, continued | 10 | 11 | 0 | 20 | 0 | 0 | 0 | 93,105 | 0.0263 USD | 9:21 |
| continued-task | M16 comparison, text, run-8, 2026-12-18 11:12 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded, continued | 15 | 15 | 0 | 25 | 1 | 0 | 0 | 121,990 | 0.0235 USD | 4:58 |
| denied-call | M16 comparison, text, run-9, 2026-12-18 11:19 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 11 | 12 | 0 | 15 | 3 | 2 | 0 | 70,085 | 0.0116 USD | 3:30 |
| denied-call | M16 comparison, text, run-10, 2026-12-18 11:23 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 9 | 10 | 0 | 16 | 0 | 1 | 0 | 54,438 | 0.0093 USD | 2:34 |
| fix-bug | M16 comparison, text, run-11, 2026-12-18 11:27 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 15 | 18 | 0 | 27 | 1 | 0 | 0 | 133,049 | 0.0246 USD | 9:13 |
| fix-bug | M16 comparison, text, run-12, 2026-12-18 11:37 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 11 | 12 | 0 | 17 | 1 | 0 | 0 | 81,656 | 0.0152 USD | 5:04 |
| generate-tests | M16 comparison, text, run-13, 2026-12-18 12:15 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 10 | 11 | 0 | 19 | 0 | 0 | 0 | 76,900 | 0.0158 USD | 8:32 |
| generate-tests | M16 comparison, text, run-14, 2026-12-18 12:29 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 11 | 12 | 0 | 18 | 1 | 0 | 0 | 83,312 | 0.0168 USD | 9:15 |
| refactor | M16 comparison, text, run-15, 2026-12-18 12:44 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 17 | 19 | 0 | 24 | 3 | 0 | 0 | 143,908 | 0.0264 USD | 11:00 |
| refactor | M16 comparison, text, run-16, 2026-12-18 12:57 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 12 | 13 | 0 | 24 | 0 | 0 | 0 | 90,231 | 0.0164 USD | 9:24 |
| use-knowledge | M16 comparison, text, run-17, 2026-12-18 13:08 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 24 | 27 | 0 | 31 | 3 | 1 | 0 | 257,846 | 0.0511 USD | 17:06 |
| use-knowledge | M16 comparison, text, run-18, 2026-12-18 13:27 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 30 | 37 | 0 | 49 | 3 | 1 | 0 | 436,080 | 0.0874 USD | 31:17 |

## Tokens

The cached and the reasoning tokens are those that the service reported; `-` says that it reported none, not that there were none.
The reviewer is the independent reviewer, whose calls and tokens are part of those of the run.

| Scenario | Run | Prompt | Cached | Completion | Reasoning | Reviewer calls | Reviewer tokens |
|---|---|---:|---:|---:|---:|---:|---:|
| add-feature | M16 comparison, text, run-1, 2026-12-18 10:36 | 65,196 | 46,976 | 8,716 | 6,701 | 1 | 8,486 |
| add-feature | M16 comparison, text, run-2, 2026-12-18 10:42 | 50,917 | 44,288 | 4,488 | 2,560 | 1 | 4,751 |
| answer-question | M16 comparison, text, run-3, 2026-12-18 10:47 | 17,125 | 14,208 | 958 | 327 | 0 | 0 |
| answer-question | M16 comparison, text, run-4, 2026-12-18 10:47 | 12,891 | 11,648 | 627 | 128 | 0 | 0 |
| change-several-files | M16 comparison, text, run-5, 2026-12-18 10:48 | 60,576 | 47,360 | 6,703 | 3,725 | 1 | 6,857 |
| change-several-files | M16 comparison, text, run-6, 2026-12-18 10:53 | 115,663 | 97,920 | 5,520 | 1,352 | 1 | 4,390 |
| continued-task | M16 comparison, text, run-7, 2026-12-18 11:02 | 65,625 | 42,880 | 27,480 | 23,991 | 2 | 32,883 |
| continued-task | M16 comparison, text, run-8, 2026-12-18 11:12 | 110,481 | 94,080 | 11,509 | 6,651 | 1 | 8,355 |
| denied-call | M16 comparison, text, run-9, 2026-12-18 11:19 | 67,633 | 59,392 | 2,452 | 746 | 1 | 1,714 |
| denied-call | M16 comparison, text, run-10, 2026-12-18 11:23 | 51,930 | 45,952 | 2,508 | 370 | 1 | 1,612 |
| fix-bug | M16 comparison, text, run-11, 2026-12-18 11:27 | 122,804 | 99,840 | 10,245 | 6,658 | 3 | 12,590 |
| fix-bug | M16 comparison, text, run-12, 2026-12-18 11:37 | 75,034 | 64,000 | 6,622 | 4,000 | 1 | 6,167 |
| generate-tests | M16 comparison, text, run-13, 2026-12-18 12:15 | 67,417 | 54,912 | 9,483 | 7,530 | 1 | 3,485 |
| generate-tests | M16 comparison, text, run-14, 2026-12-18 12:29 | 73,707 | 62,592 | 9,605 | 7,518 | 1 | 6,463 |
| refactor | M16 comparison, text, run-15, 2026-12-18 12:44 | 133,275 | 114,048 | 10,633 | 7,569 | 2 | 11,221 |
| refactor | M16 comparison, text, run-16, 2026-12-18 12:57 | 83,888 | 55,360 | 6,343 | 3,973 | 1 | 6,119 |
| use-knowledge | M16 comparison, text, run-17, 2026-12-18 13:08 | 230,231 | 196,352 | 27,615 | 23,646 | 3 | 29,030 |
| use-knowledge | M16 comparison, text, run-18, 2026-12-18 13:27 | 387,206 | 305,728 | 48,874 | 41,081 | 7 | 64,632 |

## Where runs went wrong

Every run passed its checks.

## Tools

| Tool | Calls | Failed | Refused |
|---|---:|---:|---:|
| read_file | 70 | 0 | 2 |
| update_plan | 52 | 0 | 0 |
| edit_file | 43 | 0 | 2 |
| run_tests | 38 | 3 | 0 |
| build_project | 30 | 0 | 0 |
| list_directory | 29 | 0 | 0 |
| review_code | 28 | 0 | 0 |
| complete_task | 17 | 1 | 0 |
| analyze_repository | 16 | 0 | 0 |
| record_progress | 16 | 0 | 0 |
| write_file | 16 | 0 | 1 |
| search_files | 8 | 1 | 0 |
| find_untested_code | 5 | 0 | 0 |
| find_references | 3 | 0 | 0 |
| find_symbols | 3 | 0 | 0 |
| search_documentation | 3 | 0 | 0 |
| git | 2 | 0 | 0 |
