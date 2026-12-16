# Evaluation report

9 run(s) of 9 scenario(s); 9 passed their checks.

A run passes when the agent completed the task and every check of the scenario found what it expects in what the run left behind.
Where the provider simulator answered, the tokens are estimates of four characters for a token and are marked with `~`, and no cost is known.
The duration of a run with a responder includes the time that the responder took to answer.

## Scenarios

| Scenario | What it shows | Runs | Passed | Rate |
|---|---|---:|---:|---:|
| add-feature | A feature with its tests | 1 | 1 | - |
| answer-question | An answer without a change | 1 | 1 | - |
| change-several-files | A change in several files | 1 | 1 | - |
| continued-task | A task that is continued after a limit | 1 | 1 | - |
| denied-call | A call that the permissions deny | 1 | 1 | - |
| fix-bug | A bug fix | 1 | 1 | - |
| generate-tests | Test generation | 1 | 1 | - |
| refactor | A refactoring | 1 | 1 | - |
| use-knowledge | A task that needs the knowledge tools | 1 | 1 | - |

## Runs

| Scenario | Run | Answers | Checks | Status | Iterations | Model calls | Retries | Tool calls | Unreadable | Refused | Rejected answers | Tokens | Cost | Duration |
|---|---|---|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| add-feature | blind-1, 2026-12-11 00:22 | responder (gapgpt, fabale5.2-max) | passed | succeeded | 11 | 13 | 0 | 36 | 0 | 0 | 0 | ~103,222 | - | 15:22 |
| answer-question | blind-1, 2026-12-11 00:13 | responder (gapgpt, fabale5.2-max) | passed | succeeded | 3 | 3 | 0 | 7 | 0 | 0 | 0 | ~13,373 | - | 9:27 |
| change-several-files | blind-1, 2026-12-11 01:04 | responder (gapgpt, fabale5.2-max) | passed | succeeded | 8 | 9 | 0 | 38 | 0 | 0 | 0 | ~87,376 | - | 7:21 |
| continued-task | blind-1, 2026-12-11 01:26 | responder (gapgpt, fabale5.2-max) | passed | succeeded, continued | 10 | 10 | 0 | 41 | 0 | 0 | 0 | ~81,433 | - | 11:05 |
| denied-call | blind-1, 2026-12-11 01:21 | responder (gapgpt, fabale5.2-max) | passed | succeeded | 7 | 8 | 0 | 24 | 0 | 1 | 0 | ~48,685 | - | 4:34 |
| fix-bug | blind-1, 2026-12-11 00:38 | responder (gapgpt, fabale5.2-max) | passed | succeeded | 9 | 11 | 0 | 32 | 0 | 0 | 0 | ~87,669 | - | 9:33 |
| generate-tests | blind-1, 2026-12-11 00:57 | responder (gapgpt, fabale5.2-max) | passed | succeeded | 6 | 7 | 0 | 20 | 0 | 0 | 0 | ~43,407 | - | 5:41 |
| refactor | blind-1, 2026-12-11 00:48 | responder (gapgpt, fabale5.2-max) | passed | succeeded | 8 | 9 | 0 | 33 | 0 | 0 | 0 | ~81,067 | - | 8:45 |
| use-knowledge | blind-1, 2026-12-11 01:11 | responder (gapgpt, fabale5.2-max) | passed | succeeded | 8 | 10 | 0 | 30 | 0 | 0 | 0 | ~89,142 | - | 9:16 |

## Where runs went wrong

Every run passed its checks.

## Tools

| Tool | Calls | Failed | Refused |
|---|---:|---:|---:|
| update_plan | 40 | 0 | 0 |
| read_file | 38 | 0 | 0 |
| edit_file | 25 | 0 | 1 |
| record_progress | 25 | 0 | 0 |
| run_tests | 22 | 2 | 0 |
| build_project | 21 | 0 | 0 |
| list_directory | 15 | 0 | 0 |
| review_code | 11 | 0 | 0 |
| find_untested_code | 10 | 0 | 0 |
| complete_task | 8 | 0 | 0 |
| recall | 8 | 0 | 0 |
| analyze_repository | 6 | 0 | 0 |
| find_references | 6 | 0 | 0 |
| write_file | 6 | 0 | 0 |
| find_symbols | 5 | 0 | 0 |
| git | 4 | 0 | 0 |
| search_files | 4 | 0 | 0 |
| search_documentation | 3 | 0 | 0 |
| describe_architecture | 2 | 0 | 0 |
| get_dependency_graph | 2 | 0 | 0 |
