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
| continued-task | A task that is continued after a limit | 2 | 2 | 100% |
| denied-call | A call that the permissions deny | 2 | 2 | 100% |
| fix-bug | A bug fix | 2 | 2 | 100% |
| generate-tests | Test generation | 2 | 2 | 100% |
| refactor | A refactoring | 2 | 2 | 100% |
| use-knowledge | A task that needs the knowledge tools | 2 | 1 | 50% |

## Runs

| Scenario | Run | Answers | Form | Checks | Status | Iterations | Model calls | Retries | Tool calls | Unreadable | Refused | Rejected answers | Tokens | Cost | Duration |
|---|---|---|---|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| add-feature | M16 comparison, native, hosted in Iran, run-1, 2026-12-18 10:56 | service (gapgpt, gapgpt/deepseek-v4.1-flash) | native | passed | succeeded | 8 | 9 | 0 | 9 | 0 | 0 | 0 | 48,469 | 0.0079 USD | 5:32 |
| add-feature | M16 comparison, native, hosted in Iran, run-2, 2026-12-18 11:02 | service (gapgpt, gapgpt/deepseek-v4.1-flash) | native | passed | succeeded | 9 | 10 | 0 | 15 | 0 | 0 | 0 | 56,103 | 0.0088 USD | 6:38 |
| answer-question | M16 comparison, native, hosted in Iran, run-3, 2026-12-18 11:11 | service (gapgpt, gapgpt/deepseek-v4.1-flash) | native | passed | succeeded | 6 | 6 | 0 | 8 | 0 | 0 | 0 | 27,389 | 0.0042 USD | 0:39 |
| answer-question | M16 comparison, native, hosted in Iran, run-4, 2026-12-18 11:12 | service (gapgpt, gapgpt/deepseek-v4.1-flash) | native | passed | succeeded | 3 | 3 | 0 | 6 | 0 | 0 | 0 | 13,980 | 0.0022 USD | 0:24 |
| change-several-files | M16 comparison, native, hosted in Iran, run-5, 2026-12-18 11:12 | service (gapgpt, gapgpt/deepseek-v4.1-flash) | native | passed | succeeded | 13 | 14 | 0 | 22 | 0 | 0 | 0 | 97,193 | 0.015 USD | 5:16 |
| change-several-files | M16 comparison, native, hosted in Iran, run-6, 2026-12-18 11:19 | service (gapgpt, gapgpt/deepseek-v4.1-flash) | native | passed | succeeded | 11 | 12 | 0 | 19 | 0 | 0 | 0 | 79,888 | 0.0123 USD | 4:47 |
| continued-task | M16 comparison, native, hosted in Iran, run-7, 2026-12-18 12:15 | service (gapgpt, gapgpt/deepseek-v4.1-flash) | native | passed | succeeded, continued | 13 | 13 | 0 | 17 | 0 | 0 | 0 | 87,521 | 0.0144 USD | 6:30 |
| continued-task | M16 comparison, native, hosted in Iran, run-8, 2026-12-18 12:23 | service (gapgpt, gapgpt/deepseek-v4.1-flash) | native | passed | succeeded, continued | 16 | 16 | 0 | 22 | 0 | 0 | 0 | 108,244 | 0.0172 USD | 8:12 |
| denied-call | M16 comparison, native, hosted in Iran, run-9, 2026-12-18 12:34 | service (gapgpt, gapgpt/deepseek-v4.1-flash) | native | passed | succeeded | 10 | 11 | 0 | 15 | 0 | 2 | 0 | 59,504 | 0.009 USD | 4:13 |
| denied-call | M16 comparison, native, hosted in Iran, run-10, 2026-12-18 12:40 | service (gapgpt, gapgpt/deepseek-v4.1-flash) | native | passed | succeeded | 9 | 10 | 0 | 13 | 0 | 2 | 0 | 51,981 | 0.0079 USD | 4:28 |
| fix-bug | M16 comparison, native, hosted in Iran, run-11, 2026-12-18 12:46 | service (gapgpt, gapgpt/deepseek-v4.1-flash) | native | passed | succeeded | 12 | 13 | 0 | 15 | 0 | 0 | 0 | 78,943 | 0.0122 USD | 4:52 |
| fix-bug | M16 comparison, native, hosted in Iran, run-12, 2026-12-18 12:52 | service (gapgpt, gapgpt/deepseek-v4.1-flash) | native | passed | succeeded | 15 | 17 | 0 | 18 | 0 | 0 | 0 | 107,335 | 0.0167 USD | 9:27 |
| generate-tests | M16 comparison, native, hosted in Iran, run-13, 2026-12-18 13:03 | service (gapgpt, gapgpt/deepseek-v4.1-flash) | native | passed | succeeded | 10 | 11 | 0 | 13 | 0 | 0 | 0 | 62,893 | 0.0102 USD | 6:21 |
| generate-tests | M16 comparison, native, hosted in Iran, run-14, 2026-12-18 13:15 | service (gapgpt, gapgpt/deepseek-v4.1-flash) | native | passed | succeeded | 28 | 31 | 0 | 32 | 0 | 0 | 0 | 250,254 | 0.0392 USD | 20:41 |
| refactor | M16 comparison, native, hosted in Iran, run-15, 2026-12-18 13:43 | service (gapgpt, gapgpt/deepseek-v4.1-flash) | native | passed | succeeded | 12 | 13 | 0 | 14 | 0 | 0 | 0 | 78,399 | 0.0121 USD | 10:22 |
| refactor | M16 comparison, native, hosted in Iran, run-16, 2026-12-18 13:55 | service (gapgpt, gapgpt/deepseek-v4.1-flash) | native | passed | succeeded | 17 | 19 | 0 | 20 | 0 | 0 | 0 | 127,301 | 0.0191 USD | 11:13 |
| use-knowledge | M16 comparison, native, hosted in Iran, run-17, 2026-12-18 14:08 | service (gapgpt, gapgpt/deepseek-v4.1-flash) | native | not passed | failed | 5 | 4 | 3 | 9 | 0 | 1 | 0 | 22,039 | 0.0036 USD | 1:42 |
| use-knowledge | M16 comparison, native, hosted in Iran, run-18, 2026-12-18 14:11 | service (gapgpt, gapgpt/deepseek-v4.1-flash) | native | passed | succeeded | 18 | 20 | 0 | 22 | 0 | 1 | 0 | 157,890 | 0.0245 USD | 9:18 |

## Tokens

The cached and the reasoning tokens are those that the service reported; `-` says that it reported none, not that there were none.
The reviewer is the independent reviewer, whose calls and tokens are part of those of the run.

| Scenario | Run | Prompt | Cached | Completion | Reasoning | Reviewer calls | Reviewer tokens |
|---|---|---:|---:|---:|---:|---:|---:|
| add-feature | M16 comparison, native, hosted in Iran, run-1, 2026-12-18 10:56 | 45,786 | 36,448 | 2,683 | 1,662 | 1 | 4,155 |
| add-feature | M16 comparison, native, hosted in Iran, run-2, 2026-12-18 11:02 | 53,735 | 47,136 | 2,368 | 832 | 1 | 3,319 |
| answer-question | M16 comparison, native, hosted in Iran, run-3, 2026-12-18 11:11 | 26,597 | 21,632 | 792 | 132 | 0 | 0 |
| answer-question | M16 comparison, native, hosted in Iran, run-4, 2026-12-18 11:12 | 13,441 | 11,968 | 539 | 83 | 0 | 0 |
| change-several-files | M16 comparison, native, hosted in Iran, run-5, 2026-12-18 11:12 | 93,791 | 81,408 | 3,402 | 746 | 1 | 4,096 |
| change-several-files | M16 comparison, native, hosted in Iran, run-6, 2026-12-18 11:19 | 77,196 | 68,608 | 2,692 | 260 | 1 | 3,610 |
| continued-task | M16 comparison, native, hosted in Iran, run-7, 2026-12-18 12:15 | 82,344 | 59,296 | 5,177 | 1,983 | 1 | 6,916 |
| continued-task | M16 comparison, native, hosted in Iran, run-8, 2026-12-18 12:23 | 103,234 | 86,208 | 5,010 | 1,820 | 1 | 6,189 |
| denied-call | M16 comparison, native, hosted in Iran, run-9, 2026-12-18 12:34 | 57,826 | 49,760 | 1,678 | 374 | 1 | 1,503 |
| denied-call | M16 comparison, native, hosted in Iran, run-10, 2026-12-18 12:40 | 50,428 | 45,760 | 1,553 | 356 | 1 | 1,692 |
| fix-bug | M16 comparison, native, hosted in Iran, run-11, 2026-12-18 12:46 | 76,255 | 65,536 | 2,688 | 1,040 | 1 | 3,235 |
| fix-bug | M16 comparison, native, hosted in Iran, run-12, 2026-12-18 12:52 | 103,367 | 93,888 | 3,968 | 2,185 | 2 | 6,558 |
| generate-tests | M16 comparison, native, hosted in Iran, run-13, 2026-12-18 13:03 | 59,445 | 49,984 | 3,448 | 2,190 | 1 | 2,094 |
| generate-tests | M16 comparison, native, hosted in Iran, run-14, 2026-12-18 13:15 | 239,980 | 219,808 | 10,274 | 6,743 | 3 | 7,198 |
| refactor | M16 comparison, native, hosted in Iran, run-15, 2026-12-18 13:43 | 75,551 | 64,896 | 2,848 | 1,441 | 1 | 3,534 |
| refactor | M16 comparison, native, hosted in Iran, run-16, 2026-12-18 13:55 | 124,189 | 107,808 | 3,112 | 1,056 | 2 | 5,673 |
| use-knowledge | M16 comparison, native, hosted in Iran, run-17, 2026-12-18 14:08 | 20,761 | 13,824 | 1,278 | 395 | 0 | 0 |
| use-knowledge | M16 comparison, native, hosted in Iran, run-18, 2026-12-18 14:11 | 152,159 | 133,312 | 5,731 | 2,987 | 2 | 10,747 |

## Where runs went wrong

- **use-knowledge** (M16 comparison, native, hosted in Iran, run-17, 2026-12-18 14:08), completion: The run ended as Failed: Language model call failed: GapGPT request could not be sent.
- **use-knowledge** (M16 comparison, native, hosted in Iran, run-17, 2026-12-18 14:08), tests of the repository, of the agent and of the scenario: 10 test(s) ran, and the check expects at least 11.

## Tools

| Tool | Calls | Failed | Refused |
|---|---:|---:|---:|
| read_file | 63 | 0 | 2 |
| update_plan | 34 | 2 | 0 |
| edit_file | 31 | 0 | 2 |
| run_tests | 28 | 3 | 0 |
| build_project | 22 | 0 | 0 |
| review_code | 20 | 0 | 0 |
| write_file | 19 | 0 | 1 |
| analyze_repository | 17 | 0 | 0 |
| complete_task | 17 | 2 | 0 |
| list_directory | 16 | 0 | 0 |
| find_untested_code | 6 | 0 | 0 |
| record_progress | 5 | 0 | 0 |
| search_documentation | 5 | 0 | 0 |
| find_symbols | 2 | 0 | 0 |
| git | 2 | 0 | 0 |
| run_command | 1 | 0 | 1 |
| search_files | 1 | 0 | 0 |
