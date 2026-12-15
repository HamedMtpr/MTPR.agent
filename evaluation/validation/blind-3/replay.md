# Evaluation report

6 run(s) of 5 scenario(s); 6 passed their checks.

A run passes when the agent completed the task and every check of the scenario found what it expects in what the run left behind.
Where the provider simulator answered, the tokens are estimates of four characters for a token and are marked with `~`, and no cost is known.
The duration of a run with a responder includes the time that the responder took to answer.

## Scenarios

| Scenario | What it shows | Runs | Passed | Rate |
|---|---|---:|---:|---:|
| add-feature | A feature with its tests | 1 | 1 | - |
| answer-question | An answer without a change | 1 | 1 | - |
| continued-task | A task that is continued after a limit | 1 | 1 | - |
| fix-bug | A bug fix | 1 | 1 | - |
| use-knowledge | A task that needs the knowledge tools | 2 | 2 | 100% |

## Runs

| Scenario | Run | Answers | Checks | Status | Iterations | Model calls | Retries | Tool calls | Unreadable | Refused | Rejected answers | Tokens | Cost | Duration |
|---|---|---|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| add-feature | blind-3-reference, replayed, 2026-12-15 17:07 | recording (gapgpt, simulated-model) | passed | succeeded | 13 | 15 | 0 | 37 | 0 | 0 | 0 | ~135,018 | - | 5:28 |
| answer-question | blind-3-reference, replayed, 2026-12-15 17:07 | recording (gapgpt, simulated-model) | passed | succeeded | 3 | 3 | 0 | 8 | 0 | 0 | 0 | ~14,343 | - | 0:01 |
| continued-task | blind-3-paired, replayed, 2026-12-15 16:56 | recording (gapgpt, simulated-model) | passed | succeeded, continued | 15 | 15 | 0 | 23 | 0 | 0 | 0 | ~97,333 | - | 2:18 |
| fix-bug | blind-3-paired, replayed, 2026-12-15 16:52 | recording (gapgpt, simulated-model) | passed | succeeded | 10 | 11 | 0 | 12 | 0 | 0 | 0 | ~57,400 | - | 3:19 |
| use-knowledge | blind-3-paired, replayed, 2026-12-15 16:48 | recording (gapgpt, simulated-model) | passed | succeeded | 8 | 9 | 0 | 19 | 0 | 0 | 0 | ~55,595 | - | 2:17 |
| use-knowledge | blind-3-reference, replayed, 2026-12-15 17:00 | recording (gapgpt, simulated-model) | passed | succeeded | 15 | 17 | 0 | 44 | 0 | 0 | 0 | ~188,671 | - | 5:11 |

## Where runs went wrong

Every run passed its checks.

## Tools

| Tool | Calls | Failed | Refused |
|---|---:|---:|---:|
| update_plan | 25 | 0 | 0 |
| read_file | 23 | 0 | 0 |
| record_progress | 16 | 0 | 0 |
| edit_file | 12 | 0 | 0 |
| run_tests | 10 | 2 | 0 |
| build_project | 9 | 0 | 0 |
| complete_task | 7 | 1 | 0 |
| review_code | 7 | 0 | 0 |
| analyze_repository | 5 | 0 | 0 |
| find_untested_code | 5 | 0 | 0 |
| write_file | 5 | 0 | 0 |
| list_directory | 4 | 0 | 0 |
| search_documentation | 4 | 0 | 0 |
| find_symbols | 3 | 0 | 0 |
| git | 2 | 0 | 0 |
| recall | 2 | 0 | 0 |
| remember | 2 | 0 | 0 |
| search_files | 2 | 0 | 0 |
