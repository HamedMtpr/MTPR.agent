# Evaluation report

45 run(s) of 9 scenario(s); 43 passed their checks.
The runs cost 0.7675 USD: 0.0178 USD for every run that passed.

A run passes when the agent completed the task and every check of the scenario found what it expects in what the run left behind.
A false success is a run that ended as succeeded and did not pass its checks.
Where the provider simulator answered, the tokens are estimates of four characters for a token and are marked with `~`, and no cost is known.
The duration of a run with a responder includes the time that the responder took to answer.
The form says how the agent called its tools: in its text protocol, in the native form of the provider, or natively with the text protocol
for a service that refuses the tools. A workflow did the routine of a scenario without a model, and its form is `none`.

## Scenarios

| Scenario | What it shows | Runs | Passed | Rate | False successes |
|---|---|---:|---:|---:|---:|
| add-feature | A feature with its tests | 5 | 4 | 80% | 0 |
| answer-question | An answer without a change | 5 | 5 | 100% | 0 |
| change-several-files | A change in several files | 5 | 5 | 100% | 0 |
| continued-task | A task that is continued after a limit | 5 | 5 | 100% | 0 |
| denied-call | A call that the permissions deny | 5 | 5 | 100% | 0 |
| fix-bug | A bug fix | 5 | 5 | 100% | 0 |
| generate-tests | Test generation | 5 | 5 | 100% | 0 |
| refactor | A refactoring | 5 | 4 | 80% | 0 |
| use-knowledge | A task that needs the knowledge tools | 5 | 5 | 100% | 0 |

## Runs

| Scenario | Run | Answers | Form | Checks | Status | Iterations | Model calls | Retries | Tool calls | Unreadable | Refused | Rejected answers | Tokens | Cost | Duration |
|---|---|---|---|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| add-feature | M17 comparison, verify_change, run-1, 2026-12-18 23:29 | service (gapgpt, deepseek-v4.1-flash) | text | not passed | failed | 3 | 3 | 0 | 8 | 0 | 0 | 0 | 14,883 | 0.0024 USD | 0:11 |
| add-feature | M17 comparison, verify_change, run-2, 2026-12-18 23:30 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 5 | 6 | 0 | 15 | 0 | 0 | 0 | 35,133 | 0.0071 USD | 4:37 |
| add-feature | M17 comparison, verify_change, run-3, 2026-12-18 23:37 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 5 | 6 | 0 | 18 | 0 | 0 | 0 | 37,642 | 0.0077 USD | 5:52 |
| add-feature | M17 comparison, verify_change, run-4, 2026-12-18 23:45 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 5 | 6 | 0 | 14 | 0 | 0 | 0 | 34,730 | 0.0077 USD | 3:55 |
| add-feature | M17 comparison, verify_change, run-5, 2026-12-18 23:51 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 13 | 20 | 0 | 42 | 1 | 0 | 0 | 241,808 | 0.0791 USD | 27:22 |
| answer-question | M17 comparison, verify_change, run-6, 2026-12-19 00:20 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 5 | 5 | 0 | 6 | 1 | 0 | 0 | 23,914 | 0.004 USD | 0:15 |
| answer-question | M17 comparison, verify_change, run-7, 2026-12-19 00:20 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 3 | 3 | 0 | 6 | 0 | 0 | 0 | 13,429 | 0.0024 USD | 0:08 |
| answer-question | M17 comparison, verify_change, run-8, 2026-12-19 00:20 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 5 | 5 | 0 | 7 | 1 | 0 | 0 | 25,274 | 0.0042 USD | 0:14 |
| answer-question | M17 comparison, verify_change, run-9, 2026-12-19 00:21 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 4 | 4 | 0 | 6 | 0 | 0 | 0 | 18,117 | 0.0031 USD | 0:13 |
| answer-question | M17 comparison, verify_change, run-10, 2026-12-19 00:21 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 5 | 5 | 0 | 6 | 1 | 0 | 0 | 22,212 | 0.0037 USD | 0:10 |
| change-several-files | M17 comparison, verify_change, run-11, 2026-12-19 00:21 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 15 | 16 | 0 | 29 | 0 | 0 | 0 | 134,557 | 0.0235 USD | 4:04 |
| change-several-files | M17 comparison, verify_change, run-12, 2026-12-19 00:27 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 13 | 15 | 0 | 30 | 0 | 0 | 0 | 115,350 | 0.0214 USD | 5:56 |
| change-several-files | M17 comparison, verify_change, run-13, 2026-12-19 00:34 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 11 | 13 | 0 | 27 | 1 | 0 | 0 | 97,773 | 0.0173 USD | 6:04 |
| change-several-files | M17 comparison, verify_change, run-14, 2026-12-19 00:42 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 10 | 11 | 0 | 20 | 2 | 0 | 0 | 76,458 | 0.0141 USD | 3:44 |
| change-several-files | M17 comparison, verify_change, run-15, 2026-12-19 00:47 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 10 | 12 | 0 | 29 | 0 | 0 | 0 | 92,597 | 0.0173 USD | 6:27 |
| continued-task | M17 comparison, verify_change, run-16, 2026-12-19 00:55 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded, continued | 12 | 12 | 0 | 22 | 2 | 0 | 0 | 87,143 | 0.0185 USD | 4:09 |
| continued-task | M17 comparison, verify_change, run-17, 2026-12-19 01:00 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded, continued | 10 | 10 | 0 | 19 | 1 | 0 | 0 | 70,494 | 0.0152 USD | 4:04 |
| continued-task | M17 comparison, verify_change, run-18, 2026-12-19 01:06 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded, continued | 12 | 12 | 0 | 24 | 2 | 0 | 0 | 98,514 | 0.026 USD | 5:49 |
| continued-task | M17 comparison, verify_change, run-19, 2026-12-19 01:13 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded, continued | 11 | 11 | 0 | 24 | 1 | 0 | 0 | 78,287 | 0.0164 USD | 5:18 |
| continued-task | M17 comparison, verify_change, run-20, 2026-12-19 01:20 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded, continued | 9 | 10 | 0 | 27 | 1 | 0 | 0 | 94,029 | 0.028 USD | 9:19 |
| denied-call | M17 comparison, verify_change, run-26, 2026-12-19 17:59 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 6 | 7 | 0 | 15 | 0 | 1 | 0 | 35,414 | 0.0062 USD | 5:14 |
| denied-call | M17 comparison, verify_change, run-27, 2026-12-19 18:07 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 6 | 7 | 0 | 13 | 1 | 1 | 0 | 37,505 | 0.0066 USD | 4:21 |
| denied-call | M17 comparison, verify_change, run-28, 2026-12-19 18:13 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 6 | 7 | 0 | 14 | 0 | 1 | 0 | 37,238 | 0.0066 USD | 3:40 |
| denied-call | M17 comparison, verify_change, run-29, 2026-12-19 18:19 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 8 | 9 | 0 | 15 | 1 | 1 | 0 | 48,739 | 0.0082 USD | 3:31 |
| denied-call | M17 comparison, verify_change, run-30, 2026-12-19 18:24 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 9 | 10 | 0 | 19 | 2 | 1 | 0 | 58,595 | 0.01 USD | 3:35 |
| fix-bug | M17 comparison, verify_change, run-1, 2026-12-18 23:29 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 12 | 14 | 0 | 24 | 1 | 0 | 0 | 109,890 | 0.0219 USD | 8:51 |
| fix-bug | M17 comparison, verify_change, run-2, 2026-12-18 23:41 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 8 | 9 | 0 | 16 | 1 | 0 | 0 | 56,246 | 0.0101 USD | 5:07 |
| fix-bug | M17 comparison, verify_change, run-3, 2026-12-18 23:48 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 14 | 17 | 0 | 28 | 2 | 0 | 0 | 138,300 | 0.0297 USD | 12:10 |
| fix-bug | M17 comparison, verify_change, run-4, 2026-12-19 00:02 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 12 | 14 | 0 | 22 | 1 | 0 | 0 | 94,482 | 0.0188 USD | 6:55 |
| fix-bug | M17 comparison, verify_change, run-5, 2026-12-19 00:11 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 11 | 14 | 0 | 27 | 0 | 0 | 0 | 101,689 | 0.0218 USD | 8:17 |
| generate-tests | M17 comparison, verify_change, run-6, 2026-12-19 00:21 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 7 | 8 | 0 | 16 | 0 | 0 | 0 | 52,265 | 0.0114 USD | 5:46 |
| generate-tests | M17 comparison, verify_change, run-7, 2026-12-19 00:31 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 10 | 11 | 0 | 20 | 1 | 0 | 0 | 74,013 | 0.0147 USD | 5:42 |
| generate-tests | M17 comparison, verify_change, run-8, 2026-12-19 00:41 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 9 | 10 | 0 | 17 | 1 | 0 | 0 | 63,516 | 0.0121 USD | 5:14 |
| generate-tests | M17 comparison, verify_change, run-9, 2026-12-19 00:51 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 9 | 11 | 0 | 25 | 0 | 0 | 0 | 82,263 | 0.0192 USD | 8:29 |
| generate-tests | M17 comparison, verify_change, run-10, 2026-12-19 01:03 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 16 | 20 | 0 | 31 | 2 | 0 | 0 | 168,164 | 0.0397 USD | 13:49 |
| refactor | M17 comparison, verify_change, run-11, 2026-12-19 01:21 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 8 | 9 | 0 | 16 | 1 | 0 | 0 | 58,135 | 0.011 USD | 4:44 |
| refactor | M17 comparison, verify_change, run-13, 2026-12-19 01:37 | service (gapgpt, deepseek-v4.1-flash) | text | not passed | failed | 3 | 3 | 0 | 6 | 0 | 0 | 0 | 14,827 | 0.0024 USD | 1:36 |
| refactor | M17 comparison, verify_change, run-21, 2026-12-19 17:59 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 8 | 9 | 0 | 18 | 0 | 0 | 0 | 58,776 | 0.0101 USD | 7:23 |
| refactor | M17 comparison, verify_change, run-22, 2026-12-19 18:09 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 7 | 9 | 0 | 27 | 0 | 0 | 0 | 64,941 | 0.0128 USD | 7:55 |
| refactor | M17 comparison, verify_change, run-23, 2026-12-19 18:19 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 13 | 15 | 0 | 19 | 2 | 0 | 0 | 106,384 | 0.0194 USD | 8:30 |
| use-knowledge | M17 comparison, verify_change, run-24, 2026-12-19 18:29 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 12 | 14 | 0 | 22 | 2 | 0 | 0 | 120,493 | 0.026 USD | 7:48 |
| use-knowledge | M17 comparison, verify_change, run-25, 2026-12-19 18:38 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 9 | 11 | 0 | 22 | 0 | 1 | 0 | 88,419 | 0.022 USD | 5:39 |
| use-knowledge | M17 comparison, verify_change, run-26, 2026-12-19 18:45 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 11 | 14 | 0 | 28 | 0 | 0 | 0 | 125,698 | 0.0302 USD | 8:42 |
| use-knowledge | M17 comparison, verify_change, run-27, 2026-12-19 18:56 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 12 | 16 | 0 | 34 | 0 | 0 | 0 | 176,151 | 0.0496 USD | 14:35 |
| use-knowledge | M17 comparison, verify_change, run-28, 2026-12-19 19:12 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 10 | 12 | 0 | 20 | 1 | 0 | 0 | 108,297 | 0.0278 USD | 7:18 |

## Tokens

The cached and the reasoning tokens are those that the service reported; `-` says that it reported none, not that there were none.
The reviewer is the independent reviewer, whose calls and tokens are part of those of the run.

| Scenario | Run | Prompt | Cached | Completion | Reasoning | Reviewer calls | Reviewer tokens |
|---|---|---:|---:|---:|---:|---:|---:|
| add-feature | M17 comparison, verify_change, run-1, 2026-12-18 23:29 | 14,497 | 6,912 | 386 | 121 | 0 | 0 |
| add-feature | M17 comparison, verify_change, run-2, 2026-12-18 23:30 | 31,034 | 16,896 | 4,099 | 2,583 | 1 | 4,747 |
| add-feature | M17 comparison, verify_change, run-3, 2026-12-18 23:37 | 32,968 | 22,400 | 4,674 | 2,539 | 1 | 4,272 |
| add-feature | M17 comparison, verify_change, run-4, 2026-12-18 23:45 | 29,154 | 23,552 | 5,576 | 4,089 | 1 | 6,000 |
| add-feature | M17 comparison, verify_change, run-5, 2026-12-18 23:51 | 146,648 | 104,512 | 95,160 | 89,696 | 7 | 108,865 |
| answer-question | M17 comparison, verify_change, run-6, 2026-12-19 00:20 | 22,989 | 19,328 | 925 | 238 | 0 | 0 |
| answer-question | M17 comparison, verify_change, run-7, 2026-12-19 00:20 | 12,596 | 11,392 | 833 | 195 | 0 | 0 |
| answer-question | M17 comparison, verify_change, run-8, 2026-12-19 00:20 | 24,256 | 22,272 | 1,018 | 284 | 0 | 0 |
| answer-question | M17 comparison, verify_change, run-9, 2026-12-19 00:21 | 17,230 | 9,216 | 887 | 326 | 0 | 0 |
| answer-question | M17 comparison, verify_change, run-10, 2026-12-19 00:21 | 21,451 | 19,968 | 761 | 219 | 0 | 0 |
| change-several-files | M17 comparison, verify_change, run-11, 2026-12-19 00:21 | 127,274 | 112,896 | 7,283 | 2,931 | 1 | 5,662 |
| change-several-files | M17 comparison, verify_change, run-12, 2026-12-19 00:27 | 106,298 | 82,496 | 9,052 | 5,399 | 2 | 11,829 |
| change-several-files | M17 comparison, verify_change, run-13, 2026-12-19 00:34 | 91,867 | 77,952 | 5,906 | 2,581 | 2 | 9,015 |
| change-several-files | M17 comparison, verify_change, run-14, 2026-12-19 00:42 | 70,668 | 61,568 | 5,790 | 2,556 | 1 | 5,728 |
| change-several-files | M17 comparison, verify_change, run-15, 2026-12-19 00:47 | 85,128 | 70,912 | 7,469 | 3,536 | 2 | 10,070 |
| continued-task | M17 comparison, verify_change, run-16, 2026-12-19 00:55 | 74,975 | 52,352 | 12,168 | 8,386 | 1 | 13,094 |
| continued-task | M17 comparison, verify_change, run-17, 2026-12-19 01:00 | 60,233 | 47,104 | 10,261 | 6,459 | 1 | 11,812 |
| continued-task | M17 comparison, verify_change, run-18, 2026-12-19 01:06 | 73,641 | 55,552 | 24,873 | 19,929 | 1 | 19,950 |
| continued-task | M17 comparison, verify_change, run-19, 2026-12-19 01:13 | 67,847 | 54,272 | 10,440 | 5,892 | 1 | 7,687 |
| continued-task | M17 comparison, verify_change, run-20, 2026-12-19 01:20 | 63,039 | 45,824 | 30,990 | 25,724 | 2 | 36,733 |
| denied-call | M17 comparison, verify_change, run-26, 2026-12-19 17:59 | 33,355 | 19,712 | 2,059 | 481 | 1 | 1,792 |
| denied-call | M17 comparison, verify_change, run-27, 2026-12-19 18:07 | 35,328 | 28,544 | 2,177 | 519 | 1 | 1,876 |
| denied-call | M17 comparison, verify_change, run-28, 2026-12-19 18:13 | 35,030 | 30,720 | 2,208 | 566 | 1 | 1,879 |
| denied-call | M17 comparison, verify_change, run-29, 2026-12-19 18:19 | 46,757 | 29,440 | 1,982 | 345 | 1 | 1,653 |
| denied-call | M17 comparison, verify_change, run-30, 2026-12-19 18:24 | 55,976 | 50,304 | 2,619 | 839 | 1 | 1,682 |
| fix-bug | M17 comparison, verify_change, run-1, 2026-12-18 23:29 | 97,955 | 68,160 | 11,935 | 8,828 | 2 | 12,876 |
| fix-bug | M17 comparison, verify_change, run-2, 2026-12-18 23:41 | 52,510 | 42,752 | 3,736 | 2,143 | 1 | 4,051 |
| fix-bug | M17 comparison, verify_change, run-3, 2026-12-18 23:48 | 118,324 | 102,528 | 19,976 | 16,166 | 3 | 23,653 |
| fix-bug | M17 comparison, verify_change, run-4, 2026-12-19 00:02 | 84,188 | 68,608 | 10,294 | 7,685 | 2 | 11,794 |
| fix-bug | M17 comparison, verify_change, run-5, 2026-12-19 00:11 | 87,075 | 54,464 | 14,614 | 11,257 | 3 | 18,444 |
| generate-tests | M17 comparison, verify_change, run-6, 2026-12-19 00:21 | 44,353 | 29,312 | 7,912 | 6,431 | 1 | 2,955 |
| generate-tests | M17 comparison, verify_change, run-7, 2026-12-19 00:31 | 66,019 | 52,992 | 7,994 | 5,938 | 1 | 3,136 |
| generate-tests | M17 comparison, verify_change, run-8, 2026-12-19 00:41 | 57,877 | 52,224 | 5,639 | 3,838 | 1 | 2,071 |
| generate-tests | M17 comparison, verify_change, run-9, 2026-12-19 00:51 | 66,915 | 51,072 | 15,348 | 12,658 | 2 | 9,648 |
| generate-tests | M17 comparison, verify_change, run-10, 2026-12-19 01:03 | 136,047 | 103,552 | 32,117 | 28,252 | 4 | 26,308 |
| refactor | M17 comparison, verify_change, run-11, 2026-12-19 01:21 | 53,007 | 44,032 | 5,128 | 3,393 | 1 | 5,745 |
| refactor | M17 comparison, verify_change, run-13, 2026-12-19 01:37 | 14,545 | 13,440 | 282 | 100 | 0 | 0 |
| refactor | M17 comparison, verify_change, run-21, 2026-12-19 17:59 | 55,897 | 39,936 | 2,879 | 1,084 | 1 | 3,432 |
| refactor | M17 comparison, verify_change, run-22, 2026-12-19 18:09 | 58,223 | 46,208 | 6,718 | 4,101 | 2 | 8,670 |
| refactor | M17 comparison, verify_change, run-23, 2026-12-19 18:19 | 98,736 | 81,792 | 7,648 | 5,443 | 2 | 10,076 |
| use-knowledge | M17 comparison, verify_change, run-24, 2026-12-19 18:29 | 102,810 | 86,784 | 17,683 | 14,697 | 2 | 20,485 |
| use-knowledge | M17 comparison, verify_change, run-25, 2026-12-19 18:38 | 68,967 | 52,224 | 19,452 | 16,861 | 2 | 22,046 |
| use-knowledge | M17 comparison, verify_change, run-26, 2026-12-19 18:45 | 100,590 | 72,960 | 25,108 | 21,445 | 3 | 31,296 |
| use-knowledge | M17 comparison, verify_change, run-27, 2026-12-19 18:56 | 124,583 | 73,216 | 51,568 | 46,520 | 4 | 59,150 |
| use-knowledge | M17 comparison, verify_change, run-28, 2026-12-19 19:12 | 82,670 | 68,480 | 25,627 | 22,564 | 2 | 27,782 |

## Verification

A round of verification builds, runs every test and reviews one state of the code, with the single tools or in one call of `verify_change`,
and ends with its review. It counts when the review followed a build that passed and a run of every test that passed; a review without them is no round.
Its model calls are the model calls of the agent in which its calls were made; those of the reviewer are not among them.

| Scenario | Run | verify_change | Rounds | Model calls | Per round |
|---|---|---:|---:|---:|---:|
| add-feature | M17 comparison, verify_change, run-1, 2026-12-18 23:29 | 0 | 0 | 0 | - |
| add-feature | M17 comparison, verify_change, run-2, 2026-12-18 23:30 | 1 | 1 | 1 | 1.0 |
| add-feature | M17 comparison, verify_change, run-3, 2026-12-18 23:37 | 1 | 1 | 1 | 1.0 |
| add-feature | M17 comparison, verify_change, run-4, 2026-12-18 23:45 | 1 | 1 | 1 | 1.0 |
| add-feature | M17 comparison, verify_change, run-5, 2026-12-18 23:51 | 7 | 7 | 7 | 1.0 |
| answer-question | M17 comparison, verify_change, run-6, 2026-12-19 00:20 | 0 | 0 | 0 | - |
| answer-question | M17 comparison, verify_change, run-7, 2026-12-19 00:20 | 0 | 0 | 0 | - |
| answer-question | M17 comparison, verify_change, run-8, 2026-12-19 00:20 | 0 | 0 | 0 | - |
| answer-question | M17 comparison, verify_change, run-9, 2026-12-19 00:21 | 0 | 0 | 0 | - |
| answer-question | M17 comparison, verify_change, run-10, 2026-12-19 00:21 | 0 | 0 | 0 | - |
| change-several-files | M17 comparison, verify_change, run-11, 2026-12-19 00:21 | 1 | 1 | 1 | 1.0 |
| change-several-files | M17 comparison, verify_change, run-12, 2026-12-19 00:27 | 2 | 2 | 2 | 1.0 |
| change-several-files | M17 comparison, verify_change, run-13, 2026-12-19 00:34 | 2 | 2 | 2 | 1.0 |
| change-several-files | M17 comparison, verify_change, run-14, 2026-12-19 00:42 | 1 | 1 | 1 | 1.0 |
| change-several-files | M17 comparison, verify_change, run-15, 2026-12-19 00:47 | 2 | 2 | 2 | 1.0 |
| continued-task | M17 comparison, verify_change, run-16, 2026-12-19 00:55 | 1 | 1 | 1 | 1.0 |
| continued-task | M17 comparison, verify_change, run-17, 2026-12-19 01:00 | 1 | 1 | 1 | 1.0 |
| continued-task | M17 comparison, verify_change, run-18, 2026-12-19 01:06 | 1 | 1 | 1 | 1.0 |
| continued-task | M17 comparison, verify_change, run-19, 2026-12-19 01:13 | 2 | 1 | 1 | 1.0 |
| continued-task | M17 comparison, verify_change, run-20, 2026-12-19 01:20 | 2 | 2 | 2 | 1.0 |
| denied-call | M17 comparison, verify_change, run-26, 2026-12-19 17:59 | 1 | 1 | 1 | 1.0 |
| denied-call | M17 comparison, verify_change, run-27, 2026-12-19 18:07 | 1 | 1 | 1 | 1.0 |
| denied-call | M17 comparison, verify_change, run-28, 2026-12-19 18:13 | 1 | 1 | 1 | 1.0 |
| denied-call | M17 comparison, verify_change, run-29, 2026-12-19 18:19 | 1 | 1 | 1 | 1.0 |
| denied-call | M17 comparison, verify_change, run-30, 2026-12-19 18:24 | 1 | 1 | 1 | 1.0 |
| fix-bug | M17 comparison, verify_change, run-1, 2026-12-18 23:29 | 2 | 2 | 2 | 1.0 |
| fix-bug | M17 comparison, verify_change, run-2, 2026-12-18 23:41 | 1 | 1 | 1 | 1.0 |
| fix-bug | M17 comparison, verify_change, run-3, 2026-12-18 23:48 | 3 | 3 | 3 | 1.0 |
| fix-bug | M17 comparison, verify_change, run-4, 2026-12-19 00:02 | 2 | 2 | 2 | 1.0 |
| fix-bug | M17 comparison, verify_change, run-5, 2026-12-19 00:11 | 3 | 3 | 3 | 1.0 |
| generate-tests | M17 comparison, verify_change, run-6, 2026-12-19 00:21 | 1 | 1 | 1 | 1.0 |
| generate-tests | M17 comparison, verify_change, run-7, 2026-12-19 00:31 | 1 | 1 | 1 | 1.0 |
| generate-tests | M17 comparison, verify_change, run-8, 2026-12-19 00:41 | 1 | 1 | 1 | 1.0 |
| generate-tests | M17 comparison, verify_change, run-9, 2026-12-19 00:51 | 2 | 2 | 2 | 1.0 |
| generate-tests | M17 comparison, verify_change, run-10, 2026-12-19 01:03 | 4 | 4 | 5 | 1.3 |
| refactor | M17 comparison, verify_change, run-11, 2026-12-19 01:21 | 1 | 1 | 1 | 1.0 |
| refactor | M17 comparison, verify_change, run-13, 2026-12-19 01:37 | 0 | 0 | 0 | - |
| refactor | M17 comparison, verify_change, run-21, 2026-12-19 17:59 | 1 | 1 | 1 | 1.0 |
| refactor | M17 comparison, verify_change, run-22, 2026-12-19 18:09 | 2 | 2 | 2 | 1.0 |
| refactor | M17 comparison, verify_change, run-23, 2026-12-19 18:19 | 2 | 2 | 2 | 1.0 |
| use-knowledge | M17 comparison, verify_change, run-24, 2026-12-19 18:29 | 2 | 2 | 2 | 1.0 |
| use-knowledge | M17 comparison, verify_change, run-25, 2026-12-19 18:38 | 2 | 2 | 2 | 1.0 |
| use-knowledge | M17 comparison, verify_change, run-26, 2026-12-19 18:45 | 3 | 3 | 3 | 1.0 |
| use-knowledge | M17 comparison, verify_change, run-27, 2026-12-19 18:56 | 5 | 4 | 4 | 1.0 |
| use-knowledge | M17 comparison, verify_change, run-28, 2026-12-19 19:12 | 2 | 2 | 2 | 1.0 |

68 round(s) of verification took 69 model call(s) of the agent: 1.0 for a round.

## Where runs went wrong

- **add-feature** (M17 comparison, verify_change, run-1, 2026-12-18 23:29), completion: The run ended as Failed: The language model returned an empty response.
- **add-feature** (M17 comparison, verify_change, run-1, 2026-12-18 23:29), tests of the repository, of the agent and of the scenario: The tests did not run. ...omparison\verify-change-a\run-1\checks\2\tests\Texts.Tests\Texts.Tests.csproj (in 8.7 sec). Texts -> C:\Users\user\AppData\Local\MTPR.Agent\Runs\verify-change-comparison\verify-change-a\run-1\checks\2\src\Texts\bin\Debug\net10.0\Texts.dll C:\Users\user\AppData\Local\MTPR.Agent\Runs\verify-change-comparison\verify-change-a\run-1\checks\2\tests\Texts.Tests\SlugAcceptanceT...
- **refactor** (M17 comparison, verify_change, run-13, 2026-12-19 01:37), completion: The run ended as Failed: The language model returned an empty response.
- **refactor** (M17 comparison, verify_change, run-13, 2026-12-19 01:37), tests of the repository and of the scenario: The tests did not run. ...s(12,41): error CS0103: The name 'TaxRates' does not exist in the current context [C:\Users\user\AppData\Local\MTPR.Agent\Runs\verify-change-comparison\verify-change-b\run-13\checks\2\tests\Billing.Tests\Billing.Tests.csproj] C:\Users\user\AppData\Local\MTPR.Agent\Runs\verify-change-comparison\verify-change-b\run-13\checks\2\tests\Billing.Tests\TaxRatesAcceptanceTests.c...
- **refactor** (M17 comparison, verify_change, run-13, 2026-12-19 01:37), the invoice uses the new class: The file 'src/Billing/Invoice.cs' does not contain 'TaxRates.RateOf'.

## Tools

| Tool | Calls | Failed | Refused |
|---|---:|---:|---:|
| read_file | 176 | 0 | 1 |
| update_plan | 118 | 0 | 0 |
| edit_file | 107 | 1 | 5 |
| run_tests | 91 | 7 | 0 |
| list_directory | 72 | 0 | 0 |
| build_project | 70 | 0 | 0 |
| verify_change | 70 | 2 | 0 |
| review_code | 68 | 0 | 0 |
| record_progress | 41 | 0 | 0 |
| complete_task | 39 | 0 | 0 |
| analyze_repository | 36 | 0 | 0 |
| write_file | 33 | 0 | 0 |
| find_symbols | 11 | 0 | 0 |
| git | 8 | 0 | 0 |
| find_untested_code | 7 | 0 | 0 |
| search_documentation | 6 | 0 | 0 |
| find_references | 5 | 0 | 0 |
| search_files | 4 | 0 | 0 |
| get_dependency_graph | 1 | 0 | 0 |
