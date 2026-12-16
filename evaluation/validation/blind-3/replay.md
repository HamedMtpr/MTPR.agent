# Evaluation report

12 run(s) of 9 scenario(s); 12 passed their checks.

A run passes when the agent completed the task and every check of the scenario found what it expects in what the run left behind.
Where the provider simulator answered, the tokens are estimates of four characters for a token and are marked with `~`, and no cost is known.
The duration of a run with a responder includes the time that the responder took to answer.

## Scenarios

| Scenario | What it shows | Runs | Passed | Rate |
|---|---|---:|---:|---:|
| add-feature | A feature with its tests | 1 | 1 | - |
| answer-question | An answer without a change | 1 | 1 | - |
| change-several-files | A change in several files | 1 | 1 | - |
| continued-task | A task that is continued after a limit | 2 | 2 | 100% |
| denied-call | A call that the permissions deny | 1 | 1 | - |
| fix-bug | A bug fix | 2 | 2 | 100% |
| generate-tests | Test generation | 1 | 1 | - |
| refactor | A refactoring | 1 | 1 | - |
| use-knowledge | A task that needs the knowledge tools | 2 | 2 | 100% |

## Runs

| Scenario | Run | Answers | Checks | Status | Iterations | Model calls | Retries | Tool calls | Unreadable | Refused | Rejected answers | Tokens | Cost | Duration |
|---|---|---|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| add-feature | blind-3-reference, replayed, 2026-12-15 21:23 | recording (gapgpt, simulated-model) | passed | succeeded | 13 | 15 | 0 | 37 | 0 | 0 | 0 | ~135,373 | - | 3:34 |
| answer-question | blind-3-reference, replayed, 2026-12-15 21:23 | recording (gapgpt, simulated-model) | passed | succeeded | 3 | 3 | 0 | 8 | 0 | 0 | 0 | ~14,351 | - | 0:01 |
| change-several-files | blind-3-reference, replayed, 2026-12-15 22:05 | recording (gapgpt, simulated-model) | passed | succeeded | 5 | 6 | 0 | 30 | 0 | 0 | 0 | ~50,978 | - | 3:24 |
| continued-task | blind-3-paired, replayed, 2026-12-15 21:15 | recording (gapgpt, simulated-model) | passed | succeeded, continued | 15 | 15 | 0 | 23 | 0 | 0 | 0 | ~97,446 | - | 1:55 |
| continued-task | blind-3-reference, replayed, 2026-12-15 21:53 | recording (gapgpt, simulated-model) | passed | succeeded, continued | 10 | 10 | 0 | 34 | 0 | 0 | 0 | ~79,683 | - | 4:11 |
| denied-call | blind-3-reference, replayed, 2026-12-15 21:31 | recording (gapgpt, simulated-model) | passed | succeeded | 7 | 8 | 0 | 20 | 0 | 1 | 0 | ~44,705 | - | 1:58 |
| fix-bug | blind-3-paired, replayed, 2026-12-15 21:12 | recording (gapgpt, simulated-model) | passed | succeeded | 10 | 11 | 0 | 12 | 0 | 0 | 0 | ~57,482 | - | 2:42 |
| fix-bug | blind-3-reference, replayed, 2026-12-15 21:28 | recording (gapgpt, simulated-model) | passed | succeeded | 7 | 8 | 0 | 21 | 0 | 0 | 0 | ~53,944 | - | 2:22 |
| generate-tests | blind-3-reference, replayed, 2026-12-15 21:59 | recording (gapgpt, simulated-model) | passed | succeeded | 4 | 5 | 0 | 17 | 0 | 0 | 0 | ~29,986 | - | 2:56 |
| refactor | blind-3-reference, replayed, 2026-12-15 21:35 | recording (gapgpt, simulated-model) | passed | succeeded | 8 | 9 | 0 | 25 | 0 | 0 | 0 | ~64,309 | - | 3:34 |
| use-knowledge | blind-3-paired, replayed, 2026-12-15 21:08 | recording (gapgpt, simulated-model) | passed | succeeded | 8 | 9 | 0 | 19 | 0 | 0 | 0 | ~55,821 | - | 2:20 |
| use-knowledge | blind-3-reference, replayed, 2026-12-15 21:18 | recording (gapgpt, simulated-model) | passed | succeeded | 15 | 17 | 0 | 44 | 0 | 0 | 0 | ~189,573 | - | 3:54 |

## Where runs went wrong

Every run passed its checks.

## Tools

| Tool | Calls | Failed | Refused |
|---|---:|---:|---:|
| read_file | 50 | 0 | 0 |
| update_plan | 45 | 0 | 0 |
| edit_file | 30 | 0 | 1 |
| record_progress | 27 | 0 | 0 |
| run_tests | 22 | 3 | 0 |
| build_project | 20 | 0 | 0 |
| complete_task | 13 | 1 | 0 |
| review_code | 13 | 0 | 0 |
| list_directory | 12 | 0 | 0 |
| analyze_repository | 11 | 0 | 0 |
| find_untested_code | 9 | 0 | 0 |
| write_file | 8 | 0 | 0 |
| find_symbols | 7 | 0 | 0 |
| git | 7 | 0 | 0 |
| search_documentation | 4 | 0 | 0 |
| search_files | 4 | 0 | 0 |
| find_references | 3 | 0 | 0 |
| recall | 3 | 0 | 0 |
| remember | 2 | 0 | 0 |
