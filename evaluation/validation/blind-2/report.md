# Evaluation report

9 run(s) of 9 scenario(s); 8 passed their checks.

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
| use-knowledge | A task that needs the knowledge tools | 1 | 0 | - |

## Runs

| Scenario | Run | Answers | Checks | Status | Iterations | Model calls | Retries | Tool calls | Unreadable | Refused | Rejected answers | Tokens | Cost | Duration |
|---|---|---|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| add-feature | blind-2, run-2, 2026-12-11 21:25 | responder (gapgpt, DeepSeekV4.1Flash) | passed | succeeded | 8 | 9 | 0 | 10 | 0 | 0 | 0 | ~44,939 | - | 10:14 |
| answer-question | blind-2, run-1, 2026-12-11 21:03 | responder (gapgpt, GPT-6.2ASTRA) | passed | succeeded | 4 | 4 | 0 | 3 | 0 | 0 | 0 | ~16,389 | - | 16:31 |
| change-several-files | blind-2, run-8, 2026-12-11 23:15 | responder (gapgpt, GapGPT6) | passed | succeeded | 13 | 14 | 0 | 33 | 0 | 0 | 0 | ~118,745 | - | 6:12 |
| continued-task | blind-2, run-14, 2026-12-12 00:22 | responder (gapgpt, deepseek.online.free) | passed | succeeded, continued | 17 | 17 | 0 | 23 | 0 | 0 | 3 | ~111,983 | - | 7:10 |
| denied-call | blind-2, run-10, 2026-12-11 23:46 | responder (gapgpt, terra6.1) | passed | succeeded | 8 | 9 | 0 | 21 | 0 | 1 | 0 | ~46,785 | - | 4:41 |
| fix-bug | blind-2, run-3, 2026-12-11 21:35 | responder (gapgpt, DeepSeekV4.1Flash) | passed | succeeded | 25 | 27 | 0 | 26 | 0 | 1 | 9 | ~232,596 | - | 68:05 |
| generate-tests | blind-2, run-7, 2026-12-11 23:08 | responder (gapgpt, GapGPT6) | passed | succeeded | 8 | 9 | 0 | 18 | 0 | 0 | 0 | ~50,722 | - | 5:17 |
| refactor | blind-2, run-6, 2026-12-11 22:57 | responder (gapgpt, Opus5.5) | passed | succeeded | 7 | 8 | 0 | 20 | 0 | 0 | 0 | ~45,674 | - | 9:56 |
| use-knowledge | blind-2, run-9, 2026-12-11 23:21 | responder (gapgpt, GapGPT6) | not passed | iteration limit reached | 40 | 42 | 0 | 27 | 0 | 0 | 28 | ~418,495 | - | 20:54 |

## Where runs went wrong

- **use-knowledge** (blind-2, run-9, 2026-12-11 23:21), completion: The run ended as IterationLimitReached: Stopped after 40 iterations without completing the task.

## Tools

| Tool | Calls | Failed | Refused |
|---|---:|---:|---:|
| read_file | 32 | 1 | 0 |
| update_plan | 24 | 0 | 0 |
| edit_file | 17 | 1 | 1 |
| record_progress | 15 | 0 | 0 |
| list_directory | 14 | 0 | 0 |
| run_tests | 13 | 1 | 0 |
| build_project | 11 | 0 | 0 |
| complete_task | 10 | 3 | 0 |
| review_code | 10 | 0 | 0 |
| search_files | 9 | 2 | 0 |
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
