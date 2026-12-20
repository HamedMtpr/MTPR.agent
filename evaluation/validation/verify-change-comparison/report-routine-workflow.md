# Evaluation report

5 run(s) of 1 scenario(s); 5 passed their checks.
The runs cost 0 USD: 0 USD for every run that passed.

A run passes when the agent completed the task and every check of the scenario found what it expects in what the run left behind.
A false success is a run that ended as succeeded and did not pass its checks.
Where the provider simulator answered, the tokens are estimates of four characters for a token and are marked with `~`, and no cost is known.
The duration of a run with a responder includes the time that the responder took to answer.
The form says how the agent called its tools: in its text protocol, in the native form of the provider, or natively with the text protocol
for a service that refuses the tools. A workflow did the routine of a scenario without a model, and its form is `none`.

## Scenarios

| Scenario | What it shows | Runs | Passed | Rate | False successes |
|---|---|---:|---:|---:|---:|
| verify-modules | A routine check of two modules | 5 | 5 | 100% | 0 |

## Runs

| Scenario | Run | Answers | Form | Checks | Status | Iterations | Model calls | Retries | Tool calls | Unreadable | Refused | Rejected answers | Tokens | Cost | Duration |
|---|---|---|---|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| verify-modules | M17 routine, workflow, run-1, 2026-12-19 01:52 | workflow (none, none) | none | passed | succeeded | 0 | 0 | 0 | 4 | 0 | 0 | 0 | 0 | 0 USD | 2:09 |
| verify-modules | M17 routine, workflow, run-2, 2026-12-19 01:54 | workflow (none, none) | none | passed | succeeded | 0 | 0 | 0 | 4 | 0 | 0 | 0 | 0 | 0 USD | 1:57 |
| verify-modules | M17 routine, workflow, run-3, 2026-12-19 01:56 | workflow (none, none) | none | passed | succeeded | 0 | 0 | 0 | 4 | 0 | 0 | 0 | 0 | 0 USD | 2:06 |
| verify-modules | M17 routine, workflow, run-4, 2026-12-19 01:58 | workflow (none, none) | none | passed | succeeded | 0 | 0 | 0 | 4 | 0 | 0 | 0 | 0 | 0 USD | 2:20 |
| verify-modules | M17 routine, workflow, run-5, 2026-12-19 02:00 | workflow (none, none) | none | passed | succeeded | 0 | 0 | 0 | 4 | 0 | 0 | 0 | 0 | 0 USD | 2:13 |

## Tokens

The cached and the reasoning tokens are those that the service reported; `-` says that it reported none, not that there were none.
The reviewer is the independent reviewer, whose calls and tokens are part of those of the run.

| Scenario | Run | Prompt | Cached | Completion | Reasoning | Reviewer calls | Reviewer tokens |
|---|---|---:|---:|---:|---:|---:|---:|
| verify-modules | M17 routine, workflow, run-1, 2026-12-19 01:52 | 0 | - | 0 | - | 0 | 0 |
| verify-modules | M17 routine, workflow, run-2, 2026-12-19 01:54 | 0 | - | 0 | - | 0 | 0 |
| verify-modules | M17 routine, workflow, run-3, 2026-12-19 01:56 | 0 | - | 0 | - | 0 | 0 |
| verify-modules | M17 routine, workflow, run-4, 2026-12-19 01:58 | 0 | - | 0 | - | 0 | 0 |
| verify-modules | M17 routine, workflow, run-5, 2026-12-19 02:00 | 0 | - | 0 | - | 0 | 0 |

## Verification

A round of verification builds, runs every test and reviews one state of the code, with the single tools or in one call of `verify_change`,
and ends with its review. It counts when the review followed a build that passed and a run of every test that passed; a review without them is no round.
Its model calls are the model calls of the agent in which its calls were made; those of the reviewer are not among them.

| Scenario | Run | verify_change | Rounds | Model calls | Per round |
|---|---|---:|---:|---:|---:|
| verify-modules | M17 routine, workflow, run-1, 2026-12-19 01:52 | 0 | 0 | 0 | - |
| verify-modules | M17 routine, workflow, run-2, 2026-12-19 01:54 | 0 | 0 | 0 | - |
| verify-modules | M17 routine, workflow, run-3, 2026-12-19 01:56 | 0 | 0 | 0 | - |
| verify-modules | M17 routine, workflow, run-4, 2026-12-19 01:58 | 0 | 0 | 0 | - |
| verify-modules | M17 routine, workflow, run-5, 2026-12-19 02:00 | 0 | 0 | 0 | - |

No run completed a round of verification.

## Where runs went wrong

Every run passed its checks.

## Tools

| Tool | Calls | Failed | Refused |
|---|---:|---:|---:|
| build_project | 10 | 0 | 0 |
| run_tests | 10 | 5 | 0 |
