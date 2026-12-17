# Evaluation report

18 run(s) of 9 scenario(s); 18 passed their checks.

A run passes when the agent completed the task and every check of the scenario found what it expects in what the run left behind.
Where the provider simulator answered, the tokens are estimates of four characters for a token and are marked with `~`, and no cost is known.
The duration of a run with a responder includes the time that the responder took to answer.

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

| Scenario | Run | Answers | Checks | Status | Iterations | Model calls | Retries | Tool calls | Unreadable | Refused | Rejected answers | Tokens | Cost | Duration |
|---|---|---|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| add-feature | M15 API baseline, run-1, 2026-12-17 17:12 | service (gapgpt, deepseek-v4.1-flash) | passed | succeeded | 13 | 15 | 0 | 22 | 1 | 0 | 0 | 117,008 | 0.0249 USD | 6:57 |
| add-feature | M15 API baseline, run-2, 2026-12-17 17:20 | service (gapgpt, deepseek-v4.1-flash) | passed | succeeded | 7 | 8 | 0 | 16 | 0 | 0 | 0 | 48,714 | 0.0093 USD | 3:08 |
| answer-question | M15 API baseline, run-3, 2026-12-17 17:24 | service (gapgpt, deepseek-v4.1-flash) | passed | succeeded | 3 | 3 | 0 | 6 | 0 | 0 | 0 | 14,348 | 0.0025 USD | 0:12 |
| answer-question | M15 API baseline, run-4, 2026-12-17 17:25 | service (gapgpt, deepseek-v4.1-flash) | passed | succeeded | 3 | 3 | 0 | 5 | 0 | 0 | 0 | 14,136 | 0.0025 USD | 0:10 |
| change-several-files | M15 API baseline, run-5, 2026-12-17 17:25 | service (gapgpt, deepseek-v4.1-flash) | passed | succeeded | 26 | 29 | 0 | 36 | 2 | 0 | 0 | 290,918 | 0.0603 USD | 11:37 |
| change-several-files | M15 API baseline, run-6, 2026-12-17 17:38 | service (gapgpt, deepseek-v4.1-flash) | passed | succeeded | 20 | 23 | 0 | 31 | 1 | 0 | 1 | 197,785 | 0.0348 USD | 7:36 |
| continued-task | M15 API baseline, run-7, 2026-12-17 17:46 | service (gapgpt, deepseek-v4.1-flash) | passed | succeeded, continued | 11 | 12 | 0 | 23 | 0 | 0 | 0 | 93,537 | 0.0207 USD | 4:40 |
| continued-task | M15 API baseline, run-8, 2026-12-17 17:52 | service (gapgpt, deepseek-v4.1-flash) | passed | succeeded, continued | 29 | 34 | 0 | 47 | 1 | 0 | 0 | 444,175 | 0.093 USD | 16:53 |
| denied-call | M15 API baseline, run-9, 2026-12-17 18:10 | service (gapgpt, deepseek-v4.1-flash) | passed | succeeded | 10 | 11 | 0 | 17 | 0 | 1 | 0 | 63,005 | 0.0104 USD | 2:22 |
| denied-call | M15 API baseline, run-10, 2026-12-17 18:13 | service (gapgpt, deepseek-v4.1-flash) | passed | succeeded | 8 | 9 | 0 | 17 | 0 | 2 | 0 | 51,108 | 0.0088 USD | 2:28 |
| fix-bug | M15 API baseline, run-11, 2026-12-17 18:17 | service (gapgpt, deepseek-v4.1-flash) | passed | succeeded | 11 | 13 | 0 | 26 | 0 | 0 | 0 | 112,328 | 0.0248 USD | 7:03 |
| fix-bug | M15 API baseline, run-12, 2026-12-17 18:25 | service (gapgpt, deepseek-v4.1-flash) | passed | succeeded | 13 | 15 | 0 | 21 | 1 | 0 | 0 | 108,120 | 0.0202 USD | 5:32 |
| generate-tests | M15 API baseline, run-13, 2026-12-17 18:32 | service (gapgpt, deepseek-v4.1-flash) | passed | succeeded | 11 | 12 | 0 | 19 | 1 | 0 | 0 | 98,832 | 0.0253 USD | 6:31 |
| generate-tests | M15 API baseline, run-14, 2026-12-17 18:42 | service (gapgpt, deepseek-v4.1-flash) | passed | succeeded | 20 | 24 | 0 | 30 | 1 | 0 | 0 | 225,955 | 0.0546 USD | 14:19 |
| refactor | M15 API baseline, run-15, 2026-12-17 18:59 | service (gapgpt, deepseek-v4.1-flash) | passed | succeeded | 15 | 18 | 0 | 27 | 1 | 0 | 0 | 137,319 | 0.0248 USD | 6:19 |
| refactor | M15 API baseline, run-16, 2026-12-17 19:07 | service (gapgpt, deepseek-v4.1-flash) | passed | succeeded | 10 | 12 | 0 | 25 | 0 | 0 | 0 | 89,893 | 0.0162 USD | 5:20 |
| use-knowledge | M15 API baseline, run-17, 2026-12-17 19:13 | service (gapgpt, deepseek-v4.1-flash) | passed | succeeded | 8 | 10 | 0 | 24 | 0 | 0 | 0 | 83,437 | 0.019 USD | 5:42 |
| use-knowledge | M15 API baseline, run-18, 2026-12-17 19:20 | service (gapgpt, deepseek-v4.1-flash) | passed | succeeded | 11 | 13 | 0 | 20 | 0 | 1 | 0 | 162,044 | 0.0563 USD | 9:58 |

## Where runs went wrong

Every run passed its checks.

## Tools

| Tool | Calls | Failed | Refused |
|---|---:|---:|---:|
| read_file | 74 | 0 | 1 |
| update_plan | 55 | 0 | 0 |
| edit_file | 49 | 1 | 2 |
| run_tests | 49 | 2 | 0 |
| review_code | 37 | 0 | 0 |
| build_project | 34 | 0 | 0 |
| list_directory | 25 | 0 | 0 |
| complete_task | 20 | 3 | 0 |
| record_progress | 18 | 0 | 0 |
| write_file | 18 | 0 | 1 |
| analyze_repository | 16 | 1 | 0 |
| find_untested_code | 5 | 0 | 0 |
| git | 4 | 0 | 0 |
| find_symbols | 3 | 0 | 0 |
| find_references | 2 | 0 | 0 |
| search_documentation | 2 | 0 | 0 |
| search_files | 1 | 0 | 0 |
