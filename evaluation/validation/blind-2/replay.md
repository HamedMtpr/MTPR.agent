# Evaluation report

9 run(s) of 9 scenario(s); 7 passed their checks.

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
| fix-bug | A bug fix | 1 | 0 | - |
| generate-tests | Test generation | 1 | 1 | - |
| refactor | A refactoring | 1 | 1 | - |
| use-knowledge | A task that needs the knowledge tools | 1 | 0 | - |

## Runs

| Scenario | Run | Answers | Checks | Status | Iterations | Model calls | Retries | Tool calls | Unreadable | Refused | Rejected answers | Tokens | Cost | Duration |
|---|---|---|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| add-feature | blind-2, replayed, 2026-12-12 02:28 | recording (gapgpt, as in the round) | passed | succeeded | 8 | 9 | 0 | 10 | 0 | 0 | 0 | ~45,543 | - | 0:44 |
| answer-question | blind-2, replayed, 2026-12-12 02:29 | recording (gapgpt, as in the round) | passed | succeeded | 4 | 4 | 0 | 3 | 0 | 0 | 0 | ~16,470 | - | 0:00 |
| change-several-files | blind-2, replayed, 2026-12-12 02:29 | recording (gapgpt, as in the round) | passed | succeeded | 13 | 14 | 0 | 33 | 0 | 0 | 0 | ~120,271 | - | 0:49 |
| continued-task | blind-2, replayed, 2026-12-12 02:30 | recording (gapgpt, as in the round) | passed | succeeded, continued | 17 | 17 | 0 | 23 | 3 | 0 | 0 | ~112,808 | - | 0:50 |
| denied-call | blind-2, replayed, 2026-12-12 02:32 | recording (gapgpt, as in the round) | passed | succeeded | 8 | 9 | 0 | 21 | 0 | 1 | 0 | ~47,394 | - | 0:39 |
| fix-bug | blind-2, replayed, 2026-12-12 02:33 | recording (gapgpt, as in the round) | not passed | failed | 11 | 11 | 0 | 17 | 0 | 1 | 3 | ~72,162 | - | 0:20 |
| generate-tests | blind-2, replayed, 2026-12-12 02:33 | recording (gapgpt, as in the round) | passed | succeeded | 8 | 9 | 0 | 18 | 0 | 0 | 0 | ~51,249 | - | 0:50 |
| refactor | blind-2, replayed, 2026-12-12 02:35 | recording (gapgpt, as in the round) | passed | succeeded | 7 | 8 | 0 | 20 | 0 | 0 | 0 | ~45,994 | - | 1:02 |
| use-knowledge | blind-2, replayed, 2026-12-12 02:36 | recording (gapgpt, as in the round) | not passed | failed | 15 | 17 | 0 | 27 | 0 | 0 | 3 | ~127,328 | - | 1:05 |

## Where runs went wrong

- **fix-bug** (blind-2, replayed, 2026-12-12 02:33), completion: The run ended as Failed: Stopped after 3 consecutive iterations without a successful tool call. The task is not complete: The build must pass after the last change (current state: NotRun). The tests must pass after the last change (current state: NotRun). The code must be reviewed before completion. Use the 'review_code' to...
- **use-knowledge** (blind-2, replayed, 2026-12-12 02:36), completion: The run ended as Failed: Stopped after 3 consecutive iterations without a successful tool call. The task is not complete: The code review is incomplete: The independent review failed: The reviewer found its input insufficient. It said: The supplied evidence does not show that the required company documentation search was pe...

## Tools

| Tool | Calls | Failed | Refused |
|---|---:|---:|---:|
| read_file | 31 | 1 | 0 |
| update_plan | 24 | 0 | 0 |
| edit_file | 16 | 1 | 1 |
| record_progress | 15 | 0 | 0 |
| list_directory | 14 | 0 | 0 |
| run_tests | 11 | 1 | 0 |
| build_project | 9 | 0 | 0 |
| complete_task | 9 | 3 | 0 |
| search_files | 9 | 0 | 0 |
| review_code | 8 | 0 | 0 |
| analyze_repository | 6 | 0 | 0 |
| write_file | 6 | 0 | 0 |
| read | 3 | 3 | 0 |
| find_untested_code | 2 | 0 | 0 |
| git | 2 | 0 | 0 |
| describe_architecture | 1 | 0 | 0 |
| find_references | 1 | 0 | 0 |
| find_symbols | 1 | 0 | 0 |
| get_dependency_graph | 1 | 0 | 0 |
| run_command | 1 | 0 | 1 |
| search_code | 1 | 0 | 0 |
| search_documentation | 1 | 0 | 0 |
