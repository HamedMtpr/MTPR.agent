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
| add-feature | blind-1, replayed, 2026-12-12 02:14 | recording (gapgpt, fabale5.2-max) | passed | succeeded | 11 | 13 | 0 | 36 | 0 | 0 | 0 | ~104,144 | - | 1:26 |
| answer-question | blind-1, replayed, 2026-12-12 02:16 | recording (gapgpt, fabale5.2-max) | passed | succeeded | 3 | 3 | 0 | 7 | 0 | 0 | 0 | ~13,516 | - | 0:00 |
| change-several-files | blind-1, replayed, 2026-12-12 02:16 | recording (gapgpt, fabale5.2-max) | passed | succeeded | 8 | 9 | 0 | 38 | 0 | 0 | 0 | ~88,116 | - | 1:39 |
| continued-task | blind-1, replayed, 2026-12-12 02:18 | recording (gapgpt, fabale5.2-max) | passed | succeeded, continued | 10 | 10 | 0 | 41 | 0 | 0 | 0 | ~82,081 | - | 1:51 |
| denied-call | blind-1, replayed, 2026-12-12 02:20 | recording (gapgpt, fabale5.2-max) | passed | succeeded | 7 | 8 | 0 | 24 | 0 | 1 | 0 | ~49,205 | - | 0:45 |
| fix-bug | blind-1, replayed, 2026-12-12 02:21 | recording (gapgpt, fabale5.2-max) | passed | succeeded | 9 | 11 | 0 | 32 | 0 | 0 | 0 | ~88,449 | - | 1:30 |
| generate-tests | blind-1, replayed, 2026-12-12 02:23 | recording (gapgpt, fabale5.2-max) | passed | succeeded | 6 | 7 | 0 | 20 | 0 | 0 | 0 | ~43,825 | - | 0:51 |
| refactor | blind-1, replayed, 2026-12-12 02:25 | recording (gapgpt, fabale5.2-max) | passed | succeeded | 8 | 9 | 0 | 33 | 0 | 0 | 0 | ~77,044 | - | 1:44 |
| use-knowledge | blind-1, replayed, 2026-12-12 02:27 | recording (gapgpt, fabale5.2-max) | passed | succeeded | 8 | 10 | 0 | 30 | 0 | 0 | 0 | ~92,562 | - | 1:05 |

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
