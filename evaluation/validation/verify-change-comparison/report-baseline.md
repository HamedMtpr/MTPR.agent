# Evaluation report

45 run(s) of 9 scenario(s); 44 passed their checks.
The runs cost 0.9544 USD: 0.0217 USD for every run that passed.

A run passes when the agent completed the task and every check of the scenario found what it expects in what the run left behind.
A false success is a run that ended as succeeded and did not pass its checks.
Where the provider simulator answered, the tokens are estimates of four characters for a token and are marked with `~`, and no cost is known.
The duration of a run with a responder includes the time that the responder took to answer.
The form says how the agent called its tools: in its text protocol, in the native form of the provider, or natively with the text protocol
for a service that refuses the tools. A workflow did the routine of a scenario without a model, and its form is `none`.

## Scenarios

| Scenario | What it shows | Runs | Passed | Rate | False successes |
|---|---|---:|---:|---:|---:|
| add-feature | A feature with its tests | 5 | 5 | 100% | 0 |
| answer-question | An answer without a change | 5 | 5 | 100% | 0 |
| change-several-files | A change in several files | 5 | 5 | 100% | 0 |
| continued-task | A task that is continued after a limit | 5 | 5 | 100% | 0 |
| denied-call | A call that the permissions deny | 5 | 5 | 100% | 0 |
| fix-bug | A bug fix | 5 | 4 | 80% | 0 |
| generate-tests | Test generation | 5 | 5 | 100% | 0 |
| refactor | A refactoring | 5 | 5 | 100% | 0 |
| use-knowledge | A task that needs the knowledge tools | 5 | 5 | 100% | 0 |

## Runs

| Scenario | Run | Answers | Form | Checks | Status | Iterations | Model calls | Retries | Tool calls | Unreadable | Refused | Rejected answers | Tokens | Cost | Duration |
|---|---|---|---|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| add-feature | M17 comparison, baseline, run-1, 2026-12-18 23:29 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 16 | 18 | 0 | 25 | 0 | 0 | 0 | 129,740 | 0.0236 USD | 7:16 |
| add-feature | M17 comparison, baseline, run-2, 2026-12-18 23:38 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 14 | 15 | 0 | 15 | 3 | 0 | 0 | 93,863 | 0.0169 USD | 6:32 |
| add-feature | M17 comparison, baseline, run-3, 2026-12-18 23:47 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 8 | 9 | 0 | 17 | 0 | 0 | 0 | 55,697 | 0.0105 USD | 4:05 |
| add-feature | M17 comparison, baseline, run-4, 2026-12-18 23:53 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 7 | 8 | 0 | 16 | 0 | 0 | 0 | 46,645 | 0.0083 USD | 4:43 |
| add-feature | M17 comparison, baseline, run-5, 2026-12-19 00:00 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 9 | 10 | 0 | 18 | 1 | 0 | 0 | 64,969 | 0.0126 USD | 4:58 |
| answer-question | M17 comparison, baseline, run-6, 2026-12-19 00:06 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 3 | 3 | 0 | 5 | 0 | 0 | 0 | 13,940 | 0.0024 USD | 0:09 |
| answer-question | M17 comparison, baseline, run-7, 2026-12-19 00:06 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 5 | 5 | 0 | 6 | 1 | 0 | 0 | 23,819 | 0.004 USD | 0:14 |
| answer-question | M17 comparison, baseline, run-8, 2026-12-19 00:07 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 3 | 3 | 0 | 5 | 0 | 0 | 0 | 13,190 | 0.0023 USD | 0:13 |
| answer-question | M17 comparison, baseline, run-9, 2026-12-19 00:07 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 4 | 4 | 0 | 5 | 1 | 0 | 0 | 18,346 | 0.0031 USD | 0:13 |
| answer-question | M17 comparison, baseline, run-10, 2026-12-19 00:07 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 4 | 4 | 0 | 5 | 1 | 0 | 0 | 18,449 | 0.0031 USD | 0:14 |
| change-several-files | M17 comparison, baseline, run-11, 2026-12-19 00:08 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 9 | 10 | 0 | 27 | 0 | 0 | 0 | 84,671 | 0.0151 USD | 4:49 |
| change-several-files | M17 comparison, baseline, run-12, 2026-12-19 00:14 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 10 | 11 | 0 | 31 | 0 | 0 | 0 | 113,261 | 0.0256 USD | 6:22 |
| change-several-files | M17 comparison, baseline, run-13, 2026-12-19 00:21 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 10 | 11 | 0 | 23 | 1 | 0 | 0 | 79,680 | 0.0143 USD | 3:57 |
| change-several-files | M17 comparison, baseline, run-14, 2026-12-19 00:27 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 17 | 20 | 0 | 35 | 2 | 0 | 0 | 182,566 | 0.034 USD | 8:51 |
| change-several-files | M17 comparison, baseline, run-15, 2026-12-19 00:37 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 17 | 18 | 0 | 22 | 1 | 0 | 0 | 128,645 | 0.0225 USD | 4:40 |
| continued-task | M17 comparison, baseline, run-16, 2026-12-19 00:44 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded, continued | 12 | 12 | 0 | 22 | 1 | 0 | 0 | 84,278 | 0.0175 USD | 5:45 |
| continued-task | M17 comparison, baseline, run-17, 2026-12-19 00:51 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded, continued | 12 | 12 | 0 | 28 | 1 | 0 | 0 | 81,414 | 0.0169 USD | 3:49 |
| continued-task | M17 comparison, baseline, run-18, 2026-12-19 00:57 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded, continued | 11 | 12 | 0 | 28 | 0 | 0 | 0 | 111,104 | 0.0301 USD | 7:50 |
| continued-task | M17 comparison, baseline, run-19, 2026-12-19 01:06 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded, continued | 28 | 30 | 0 | 36 | 1 | 0 | 0 | 341,416 | 0.0789 USD | 15:44 |
| continued-task | M17 comparison, baseline, run-20, 2026-12-19 01:23 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded, continued | 12 | 12 | 0 | 21 | 1 | 0 | 0 | 84,899 | 0.0169 USD | 4:16 |
| denied-call | M17 comparison, baseline, run-21, 2026-12-19 01:29 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 9 | 10 | 0 | 15 | 1 | 1 | 0 | 52,385 | 0.0087 USD | 4:17 |
| denied-call | M17 comparison, baseline, run-26, 2026-12-19 17:59 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 10 | 11 | 0 | 17 | 1 | 2 | 0 | 60,842 | 0.0104 USD | 5:26 |
| denied-call | M17 comparison, baseline, run-27, 2026-12-19 18:07 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 9 | 10 | 0 | 22 | 0 | 1 | 0 | 64,529 | 0.0112 USD | 4:53 |
| denied-call | M17 comparison, baseline, run-28, 2026-12-19 18:13 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 7 | 8 | 0 | 17 | 0 | 1 | 0 | 42,111 | 0.0075 USD | 3:23 |
| denied-call | M17 comparison, baseline, run-29, 2026-12-19 18:18 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 7 | 8 | 0 | 16 | 0 | 1 | 0 | 41,457 | 0.0073 USD | 4:11 |
| fix-bug | M17 comparison, baseline, run-1, 2026-12-18 23:29 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 11 | 13 | 0 | 19 | 1 | 0 | 0 | 103,064 | 0.0267 USD | 9:32 |
| fix-bug | M17 comparison, baseline, run-2, 2026-12-18 23:41 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 14 | 16 | 0 | 27 | 0 | 0 | 0 | 126,038 | 0.0262 USD | 9:07 |
| fix-bug | M17 comparison, baseline, run-3, 2026-12-18 23:52 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 20 | 23 | 0 | 29 | 1 | 0 | 0 | 182,639 | 0.0337 USD | 11:44 |
| fix-bug | M17 comparison, baseline, run-4, 2026-12-19 00:05 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 10 | 11 | 0 | 16 | 0 | 0 | 0 | 70,633 | 0.0136 USD | 3:45 |
| fix-bug | M17 comparison, baseline, run-5, 2026-12-19 00:10 | service (gapgpt, deepseek-v4.1-flash) | text | not passed | failed | 2 | 2 | 0 | 3 | 0 | 0 | 0 | 8,718 | 0.0014 USD | 0:08 |
| generate-tests | M17 comparison, baseline, run-6, 2026-12-19 00:12 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 10 | 12 | 0 | 18 | 0 | 0 | 0 | 93,109 | 0.0253 USD | 7:20 |
| generate-tests | M17 comparison, baseline, run-7, 2026-12-19 00:24 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 17 | 19 | 0 | 20 | 2 | 0 | 0 | 138,821 | 0.0271 USD | 8:04 |
| generate-tests | M17 comparison, baseline, run-8, 2026-12-19 00:36 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 15 | 17 | 0 | 21 | 2 | 0 | 0 | 121,870 | 0.0247 USD | 7:36 |
| generate-tests | M17 comparison, baseline, run-9, 2026-12-19 00:49 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 10 | 11 | 0 | 19 | 0 | 0 | 0 | 87,139 | 0.0216 USD | 6:57 |
| generate-tests | M17 comparison, baseline, run-10, 2026-12-19 01:00 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 10 | 11 | 0 | 21 | 0 | 0 | 0 | 81,047 | 0.0166 USD | 5:24 |
| refactor | M17 comparison, baseline, run-11, 2026-12-19 01:10 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 14 | 16 | 0 | 23 | 1 | 0 | 0 | 113,734 | 0.0204 USD | 6:17 |
| refactor | M17 comparison, baseline, run-12, 2026-12-19 01:18 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 14 | 16 | 0 | 24 | 1 | 0 | 0 | 131,432 | 0.0323 USD | 9:17 |
| refactor | M17 comparison, baseline, run-21, 2026-12-19 17:59 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 16 | 18 | 0 | 28 | 0 | 0 | 0 | 142,846 | 0.0249 USD | 12:28 |
| refactor | M17 comparison, baseline, run-22, 2026-12-19 18:14 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 24 | 28 | 0 | 34 | 1 | 0 | 0 | 253,798 | 0.0461 USD | 13:14 |
| refactor | M17 comparison, baseline, run-23, 2026-12-19 18:29 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 18 | 21 | 0 | 28 | 1 | 0 | 0 | 187,966 | 0.0397 USD | 11:39 |
| use-knowledge | M17 comparison, baseline, run-24, 2026-12-19 18:42 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 13 | 15 | 0 | 22 | 2 | 0 | 0 | 150,522 | 0.0335 USD | 8:37 |
| use-knowledge | M17 comparison, baseline, run-25, 2026-12-19 18:52 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 13 | 15 | 0 | 28 | 0 | 1 | 0 | 134,848 | 0.0275 USD | 7:10 |
| use-knowledge | M17 comparison, baseline, run-26, 2026-12-19 19:01 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 12 | 14 | 0 | 21 | 0 | 0 | 0 | 124,386 | 0.0293 USD | 6:46 |
| use-knowledge | M17 comparison, baseline, run-27, 2026-12-19 19:08 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 11 | 13 | 0 | 22 | 0 | 0 | 0 | 116,080 | 0.0263 USD | 6:34 |
| use-knowledge | M17 comparison, baseline, run-28, 2026-12-19 19:16 | service (gapgpt, deepseek-v4.1-flash) | text | passed | succeeded | 23 | 27 | 0 | 36 | 1 | 0 | 0 | 276,265 | 0.0537 USD | 10:40 |

## Tokens

The cached and the reasoning tokens are those that the service reported; `-` says that it reported none, not that there were none.
The reviewer is the independent reviewer, whose calls and tokens are part of those of the run.

| Scenario | Run | Prompt | Cached | Completion | Reasoning | Reviewer calls | Reviewer tokens |
|---|---|---:|---:|---:|---:|---:|---:|
| add-feature | M17 comparison, baseline, run-1, 2026-12-18 23:29 | 120,442 | 82,496 | 9,298 | 6,111 | 2 | 9,613 |
| add-feature | M17 comparison, baseline, run-2, 2026-12-18 23:38 | 87,497 | 74,496 | 6,366 | 4,007 | 1 | 5,516 |
| add-feature | M17 comparison, baseline, run-3, 2026-12-18 23:47 | 50,949 | 44,160 | 4,748 | 2,741 | 1 | 4,612 |
| add-feature | M17 comparison, baseline, run-4, 2026-12-18 23:53 | 43,701 | 34,688 | 2,944 | 1,321 | 1 | 3,708 |
| add-feature | M17 comparison, baseline, run-5, 2026-12-19 00:00 | 58,661 | 33,024 | 6,308 | 4,291 | 1 | 6,076 |
| answer-question | M17 comparison, baseline, run-6, 2026-12-19 00:06 | 13,271 | 11,520 | 669 | 128 | 0 | 0 |
| answer-question | M17 comparison, baseline, run-7, 2026-12-19 00:06 | 22,954 | 20,224 | 865 | 209 | 0 | 0 |
| answer-question | M17 comparison, baseline, run-8, 2026-12-19 00:07 | 12,433 | 7,488 | 757 | 198 | 0 | 0 |
| answer-question | M17 comparison, baseline, run-9, 2026-12-19 00:07 | 17,505 | 11,520 | 841 | 260 | 0 | 0 |
| answer-question | M17 comparison, baseline, run-10, 2026-12-19 00:07 | 17,681 | 16,192 | 768 | 179 | 0 | 0 |
| change-several-files | M17 comparison, baseline, run-11, 2026-12-19 00:08 | 79,334 | 66,560 | 5,337 | 1,394 | 1 | 4,480 |
| change-several-files | M17 comparison, baseline, run-12, 2026-12-19 00:14 | 94,079 | 73,728 | 19,182 | 14,985 | 1 | 17,966 |
| change-several-files | M17 comparison, baseline, run-13, 2026-12-19 00:21 | 74,561 | 60,800 | 5,119 | 2,151 | 1 | 5,161 |
| change-several-files | M17 comparison, baseline, run-14, 2026-12-19 00:27 | 167,853 | 146,688 | 14,713 | 9,031 | 3 | 19,050 |
| change-several-files | M17 comparison, baseline, run-15, 2026-12-19 00:37 | 121,521 | 111,808 | 7,124 | 3,707 | 1 | 6,488 |
| continued-task | M17 comparison, baseline, run-16, 2026-12-19 00:44 | 73,505 | 55,808 | 10,773 | 6,533 | 1 | 6,884 |
| continued-task | M17 comparison, baseline, run-17, 2026-12-19 00:51 | 71,061 | 55,680 | 10,353 | 6,322 | 1 | 9,358 |
| continued-task | M17 comparison, baseline, run-18, 2026-12-19 00:57 | 81,261 | 59,136 | 29,843 | 24,930 | 2 | 33,560 |
| continued-task | M17 comparison, baseline, run-19, 2026-12-19 01:06 | 279,935 | 232,320 | 61,481 | 55,563 | 3 | 70,147 |
| continued-task | M17 comparison, baseline, run-20, 2026-12-19 01:23 | 75,552 | 61,056 | 9,347 | 5,077 | 1 | 7,950 |
| denied-call | M17 comparison, baseline, run-21, 2026-12-19 01:29 | 50,416 | 41,536 | 1,969 | 379 | 1 | 1,604 |
| denied-call | M17 comparison, baseline, run-26, 2026-12-19 17:59 | 57,922 | 44,800 | 2,920 | 951 | 1 | 1,649 |
| denied-call | M17 comparison, baseline, run-27, 2026-12-19 18:07 | 61,117 | 52,352 | 3,412 | 832 | 1 | 1,570 |
| denied-call | M17 comparison, baseline, run-28, 2026-12-19 18:13 | 39,484 | 34,944 | 2,627 | 904 | 1 | 2,013 |
| denied-call | M17 comparison, baseline, run-29, 2026-12-19 18:18 | 39,117 | 33,792 | 2,340 | 576 | 1 | 1,725 |
| fix-bug | M17 comparison, baseline, run-1, 2026-12-18 23:29 | 78,170 | 62,080 | 24,894 | 11,596 | 2 | 26,706 |
| fix-bug | M17 comparison, baseline, run-2, 2026-12-18 23:41 | 109,747 | 95,744 | 16,291 | 13,572 | 2 | 17,696 |
| fix-bug | M17 comparison, baseline, run-3, 2026-12-18 23:52 | 168,658 | 140,928 | 13,981 | 10,044 | 3 | 16,387 |
| fix-bug | M17 comparison, baseline, run-4, 2026-12-19 00:05 | 64,057 | 57,472 | 6,576 | 4,690 | 1 | 6,740 |
| fix-bug | M17 comparison, baseline, run-5, 2026-12-19 00:10 | 8,529 | 8,192 | 189 | 25 | 0 | 0 |
| generate-tests | M17 comparison, baseline, run-6, 2026-12-19 00:12 | 67,872 | 59,136 | 25,237 | 22,730 | 2 | 19,654 |
| generate-tests | M17 comparison, baseline, run-7, 2026-12-19 00:24 | 124,791 | 99,456 | 14,030 | 11,767 | 2 | 10,327 |
| generate-tests | M17 comparison, baseline, run-8, 2026-12-19 00:36 | 107,607 | 94,336 | 14,263 | 11,913 | 2 | 11,359 |
| generate-tests | M17 comparison, baseline, run-9, 2026-12-19 00:49 | 68,278 | 57,728 | 18,861 | 16,608 | 1 | 13,843 |
| generate-tests | M17 comparison, baseline, run-10, 2026-12-19 01:00 | 71,066 | 64,512 | 9,981 | 7,574 | 1 | 4,060 |
| refactor | M17 comparison, baseline, run-11, 2026-12-19 01:10 | 106,215 | 86,528 | 7,519 | 5,010 | 2 | 9,356 |
| refactor | M17 comparison, baseline, run-12, 2026-12-19 01:18 | 103,482 | 91,392 | 27,950 | 25,384 | 2 | 29,634 |
| refactor | M17 comparison, baseline, run-21, 2026-12-19 17:59 | 135,218 | 120,064 | 7,628 | 4,600 | 2 | 8,904 |
| refactor | M17 comparison, baseline, run-22, 2026-12-19 18:14 | 235,885 | 206,720 | 17,913 | 14,548 | 4 | 23,921 |
| refactor | M17 comparison, baseline, run-23, 2026-12-19 18:29 | 162,384 | 146,176 | 25,582 | 22,756 | 3 | 29,624 |
| use-knowledge | M17 comparison, baseline, run-24, 2026-12-19 18:42 | 126,154 | 98,816 | 24,368 | 20,386 | 2 | 26,217 |
| use-knowledge | M17 comparison, baseline, run-25, 2026-12-19 18:52 | 118,768 | 93,440 | 16,080 | 11,886 | 2 | 18,037 |
| use-knowledge | M17 comparison, baseline, run-26, 2026-12-19 19:01 | 100,823 | 83,328 | 23,563 | 21,012 | 2 | 26,832 |
| use-knowledge | M17 comparison, baseline, run-27, 2026-12-19 19:08 | 96,359 | 79,232 | 19,721 | 16,314 | 2 | 22,847 |
| use-knowledge | M17 comparison, baseline, run-28, 2026-12-19 19:16 | 249,036 | 192,832 | 27,229 | 22,401 | 4 | 37,731 |

## Verification

A round of verification builds, runs every test and reviews one state of the code, with the single tools or in one call of `verify_change`,
and ends with its review. It counts when the review followed a build that passed and a run of every test that passed; a review without them is no round.
Its model calls are the model calls of the agent in which its calls were made; those of the reviewer are not among them.

| Scenario | Run | verify_change | Rounds | Model calls | Per round |
|---|---|---:|---:|---:|---:|
| add-feature | M17 comparison, baseline, run-1, 2026-12-18 23:29 | 0 | 2 | 5 | 2.5 |
| add-feature | M17 comparison, baseline, run-2, 2026-12-18 23:38 | 0 | 1 | 3 | 3.0 |
| add-feature | M17 comparison, baseline, run-3, 2026-12-18 23:47 | 0 | 1 | 2 | 2.0 |
| add-feature | M17 comparison, baseline, run-4, 2026-12-18 23:53 | 0 | 1 | 3 | 3.0 |
| add-feature | M17 comparison, baseline, run-5, 2026-12-19 00:00 | 0 | 1 | 3 | 3.0 |
| answer-question | M17 comparison, baseline, run-6, 2026-12-19 00:06 | 0 | 0 | 0 | - |
| answer-question | M17 comparison, baseline, run-7, 2026-12-19 00:06 | 0 | 0 | 0 | - |
| answer-question | M17 comparison, baseline, run-8, 2026-12-19 00:07 | 0 | 0 | 0 | - |
| answer-question | M17 comparison, baseline, run-9, 2026-12-19 00:07 | 0 | 0 | 0 | - |
| answer-question | M17 comparison, baseline, run-10, 2026-12-19 00:07 | 0 | 0 | 0 | - |
| change-several-files | M17 comparison, baseline, run-11, 2026-12-19 00:08 | 0 | 1 | 3 | 3.0 |
| change-several-files | M17 comparison, baseline, run-12, 2026-12-19 00:14 | 0 | 1 | 3 | 3.0 |
| change-several-files | M17 comparison, baseline, run-13, 2026-12-19 00:21 | 0 | 1 | 3 | 3.0 |
| change-several-files | M17 comparison, baseline, run-14, 2026-12-19 00:27 | 0 | 3 | 6 | 2.0 |
| change-several-files | M17 comparison, baseline, run-15, 2026-12-19 00:37 | 0 | 1 | 3 | 3.0 |
| continued-task | M17 comparison, baseline, run-16, 2026-12-19 00:44 | 0 | 1 | 3 | 3.0 |
| continued-task | M17 comparison, baseline, run-17, 2026-12-19 00:51 | 0 | 1 | 2 | 2.0 |
| continued-task | M17 comparison, baseline, run-18, 2026-12-19 00:57 | 0 | 2 | 4 | 2.0 |
| continued-task | M17 comparison, baseline, run-19, 2026-12-19 01:06 | 0 | 2 | 6 | 3.0 |
| continued-task | M17 comparison, baseline, run-20, 2026-12-19 01:23 | 0 | 1 | 2 | 2.0 |
| denied-call | M17 comparison, baseline, run-21, 2026-12-19 01:29 | 0 | 1 | 3 | 3.0 |
| denied-call | M17 comparison, baseline, run-26, 2026-12-19 17:59 | 0 | 1 | 3 | 3.0 |
| denied-call | M17 comparison, baseline, run-27, 2026-12-19 18:07 | 0 | 1 | 2 | 2.0 |
| denied-call | M17 comparison, baseline, run-28, 2026-12-19 18:13 | 0 | 1 | 2 | 2.0 |
| denied-call | M17 comparison, baseline, run-29, 2026-12-19 18:18 | 0 | 1 | 2 | 2.0 |
| fix-bug | M17 comparison, baseline, run-1, 2026-12-18 23:29 | 0 | 1 | 3 | 3.0 |
| fix-bug | M17 comparison, baseline, run-2, 2026-12-18 23:41 | 0 | 1 | 2 | 2.0 |
| fix-bug | M17 comparison, baseline, run-3, 2026-12-18 23:52 | 0 | 3 | 7 | 2.3 |
| fix-bug | M17 comparison, baseline, run-4, 2026-12-19 00:05 | 0 | 1 | 3 | 3.0 |
| fix-bug | M17 comparison, baseline, run-5, 2026-12-19 00:10 | 0 | 0 | 0 | - |
| generate-tests | M17 comparison, baseline, run-6, 2026-12-19 00:12 | 0 | 1 | 2 | 2.0 |
| generate-tests | M17 comparison, baseline, run-7, 2026-12-19 00:24 | 0 | 1 | 3 | 3.0 |
| generate-tests | M17 comparison, baseline, run-8, 2026-12-19 00:36 | 0 | 1 | 3 | 3.0 |
| generate-tests | M17 comparison, baseline, run-9, 2026-12-19 00:49 | 0 | 1 | 2 | 2.0 |
| generate-tests | M17 comparison, baseline, run-10, 2026-12-19 01:00 | 0 | 1 | 2 | 2.0 |
| refactor | M17 comparison, baseline, run-11, 2026-12-19 01:10 | 0 | 2 | 5 | 2.5 |
| refactor | M17 comparison, baseline, run-12, 2026-12-19 01:18 | 0 | 2 | 6 | 3.0 |
| refactor | M17 comparison, baseline, run-21, 2026-12-19 17:59 | 0 | 2 | 6 | 3.0 |
| refactor | M17 comparison, baseline, run-22, 2026-12-19 18:14 | 0 | 3 | 9 | 3.0 |
| refactor | M17 comparison, baseline, run-23, 2026-12-19 18:29 | 0 | 3 | 9 | 3.0 |
| use-knowledge | M17 comparison, baseline, run-24, 2026-12-19 18:42 | 0 | 2 | 4 | 2.0 |
| use-knowledge | M17 comparison, baseline, run-25, 2026-12-19 18:52 | 0 | 1 | 3 | 3.0 |
| use-knowledge | M17 comparison, baseline, run-26, 2026-12-19 19:01 | 0 | 2 | 4 | 2.0 |
| use-knowledge | M17 comparison, baseline, run-27, 2026-12-19 19:08 | 0 | 2 | 6 | 3.0 |
| use-knowledge | M17 comparison, baseline, run-28, 2026-12-19 19:16 | 0 | 4 | 9 | 2.3 |

59 round(s) of verification took 151 model call(s) of the agent: 2.6 for a round.

## Where runs went wrong

- **fix-bug** (M17 comparison, baseline, run-5, 2026-12-19 00:10), completion: The run ended as Failed: The language model returned an empty response.
- **fix-bug** (M17 comparison, baseline, run-5, 2026-12-19 00:10), tests of the repository, of the agent and of the scenario: 3 of 10 test(s) failed: Paging.Tests.PagerAcceptanceTests.PageCount_Should_CountALastPageThatIsNotFull(items: 1, pageSize: 10, expected: 1), Paging.Tests.PagerAcceptanceTests.PageCount_Should_CountALastPageThatIsNotFull(items: 21, pageSize: 10, expected: 3), Paging.Tests.PagerAcceptanceTests.Page_Should_ReturnTheItemsOfALastPageThatIsNotFull.

## Tools

| Tool | Calls | Failed | Refused |
|---|---:|---:|---:|
| read_file | 191 | 0 | 1 |
| update_plan | 133 | 0 | 0 |
| edit_file | 97 | 2 | 5 |
| run_tests | 90 | 5 | 0 |
| list_directory | 75 | 0 | 0 |
| review_code | 68 | 0 | 0 |
| build_project | 67 | 2 | 0 |
| complete_task | 49 | 9 | 0 |
| analyze_repository | 36 | 2 | 0 |
| record_progress | 36 | 0 | 0 |
| write_file | 34 | 0 | 1 |
| find_untested_code | 16 | 0 | 0 |
| git | 16 | 2 | 0 |
| search_documentation | 11 | 0 | 0 |
| search_files | 8 | 2 | 0 |
| find_symbols | 6 | 0 | 0 |
| find_references | 3 | 0 | 0 |
