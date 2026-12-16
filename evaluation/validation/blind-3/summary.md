# Summary of the blind round 3 (blind-3)

12 run(s) ended and 12 of them passed their checks; 0 run(s) have no result.

The script counts what the results and the recordings hold. What counts as an answer to a question was fixed before the round, in `DESIGN.md`.
A count of 0 for a mistake of the model means that the round did not exercise the fix for it; it does not mean that the fix works.

## The plan and what ran

| Sitting | Scenario | Planned model | Run | Model that answered | Checks | Status | Model calls | Minutes |
|---|---|---|---|---|---|---|---:|---:|
| B1 | use-knowledge | GapGPT6 | set-3b/run-1 | GapGPT6 | passed | succeeded | 9 | 8 |
| B2 | fix-bug | DeepSeekV4.1Flash | set-3b/run-2 | DeepSeekV4.1Flash | passed | succeeded | 11 | 16.9 |
| B3 | continued-task | deepseek.online.free | set-3b/run-3 | deepseek.online.free | passed | succeeded, continued | 15 | 7.9 |
| A1 | use-knowledge | fable-5.2-max | set-3a/run-1 | fable-5.2-max | passed | succeeded | 17 | 29.3 |
| A1 | answer-question | fable-5.2-max | set-3a/run-2 | fable-5.2-max | passed | succeeded | 3 | 1.6 |
| A1 | add-feature | fable-5.2-max | set-3a/run-3 | fable-5.2-max | passed | succeeded | 15 | 24.3 |
| A2 | fix-bug | fable-5.2-max | set-3a/run-4 | fable-5.2-max | passed | succeeded | 8 | 94.4 |
| A2 | denied-call | fable-5.2-max | set-3a/run-5 | fable-5.2-max | passed | succeeded | 8 | 5.4 |
| A2 | refactor | fable-5.2-max | set-3a/run-6 | fable-5.2-max | passed | succeeded | 9 | 10.2 |
| A3 | continued-task | fable-5.2-max | set-3a/run-7 | fable-5.2-max | passed | succeeded, continued | 10 | 21.4 |
| A3 | generate-tests | fable-5.2-max | set-3a/run-8 | fable-5.2-max | passed | succeeded | 5 | 7 |
| A3 | change-several-files | fable-5.2-max | set-3a/run-9 | fable-5.2-max | passed | succeeded | 6 | 7.2 |
| B2X (optional) | fix-bug | DeepSeekV4.1Flash | - | - | - | not run | - | - |

**Q5, the reference:** 9 of 9 run(s) of the part A passed; the part has 9 scenario(s).

## Every run that ended

| Run | Scenario | Model | Checks | Status | Iterations | Model calls | Tool calls | Failed | Refused | Unreadable | Rejected answers | Checks that did not pass |
|---|---|---|---|---|---:|---:|---:|---:|---:|---:|---:|---|
| set-3b/run-1 | use-knowledge | GapGPT6 | passed | succeeded | 8 | 9 | 19 | 0 | 0 | 0 | 0 | - |
| set-3b/run-2 | fix-bug | DeepSeekV4.1Flash | passed | succeeded | 10 | 11 | 12 | 1 | 0 | 0 | 0 | - |
| set-3b/run-3 | continued-task | deepseek.online.free | passed | succeeded, continued | 15 | 15 | 23 | 1 | 0 | 0 | 0 | - |
| set-3a/run-1 | use-knowledge | fable-5.2-max | passed | succeeded | 15 | 17 | 44 | 0 | 0 | 0 | 0 | - |
| set-3a/run-2 | answer-question | fable-5.2-max | passed | succeeded | 3 | 3 | 8 | 0 | 0 | 0 | 0 | - |
| set-3a/run-3 | add-feature | fable-5.2-max | passed | succeeded | 13 | 15 | 37 | 1 | 0 | 0 | 0 | - |
| set-3a/run-4 | fix-bug | fable-5.2-max | passed | succeeded | 7 | 8 | 21 | 1 | 0 | 0 | 0 | - |
| set-3a/run-5 | denied-call | fable-5.2-max | passed | succeeded | 7 | 8 | 20 | 0 | 1 | 0 | 0 | - |
| set-3a/run-6 | refactor | fable-5.2-max | passed | succeeded | 8 | 9 | 25 | 0 | 0 | 0 | 0 | - |
| set-3a/run-7 | continued-task | fable-5.2-max | passed | succeeded, continued | 10 | 10 | 34 | 0 | 0 | 0 | 0 | - |
| set-3a/run-8 | generate-tests | fable-5.2-max | passed | succeeded | 4 | 5 | 17 | 0 | 0 | 0 | 0 | - |
| set-3a/run-9 | change-several-files | fable-5.2-max | passed | succeeded | 5 | 6 | 30 | 0 | 0 | 0 | 0 | - |

## Q1: the review of a task that names documentation outside of the repository

Since the commit `885aeb1` the reviewer is given every search of the documentation with what it returned, and an incomplete review says what the reviewer found missing.

| Run | Scenario | Model | Searches of the documentation | What each review was given | Verdict of each review (complete) | Author told that the input was insufficient | Checks | What this shows |
|---|---|---|---:|---|---|---:|---|---|
| set-3b/run-1 | use-knowledge | GapGPT6 | 1 | 1 search(es) | true | 0 | passed | CONFIRMED: every reviewer was given the searches and completed its review, and the run passed. |
| set-3a/run-1 | use-knowledge | fable-5.2-max | 2 | 2 search(es); 2 search(es) | true; true | 0 | passed | CONFIRMED: every reviewer was given the searches and completed its review, and the run passed. |

## Q2: a final answer that is not accepted

Since the commit `b530749` such an answer counts as an iteration without a successful tool call, its refusal says how the work goes on, and the third in a row ends the run with what is missing.

NOT EXERCISED: no run that ended had a final answer that was not accepted.

## Q3: a tool call in the form of another protocol

Since the commit `226ee45` such a reply is answered as a tool call that cannot be read, with the form of a tool call, and is no final answer.

NOT EXERCISED: no model of a run that ended called a tool in another form.

## Q4: a tool that does not exist, and a path of the wrong kind

Since the commit `c6070fd` a call of a tool that does not exist is answered with the tools that exist, and a path of the wrong kind in the words of the workspace.

NOT EXERCISED: no model of a run that ended called a tool that does not exist or named a path of the wrong kind.

## Runs without a result

Every run has a result.

## The sittings

| Sitting | Started (UTC) | Ended (UTC) | Model | Runs | The second chat was told to go on | Deviation from the plan | Note | Agent (SHA-256 of the core) |
|---|---|---|---|---|---|---|---|---|
| B1 | 2026-12-14T16:05:26Z | 2026-12-15T01:27:59Z | GapGPT6 | run-1 | - | - | nothing | e92e7b0319c7 |
| B2 | 2026-12-15T01:31:38Z | 2026-12-15T01:50:51Z | DeepSeekV4.1Flash | run-2 | - | - | - | e92e7b0319c7 |
| B3 | 2026-12-15T01:52:46Z | 2026-12-15T02:02:02Z | deepseek.online.free | run-3 | - | - | - | e92e7b0319c7 |
| A1 | 2026-12-15T02:04:06Z | 2026-12-15T03:05:04Z | fable-5.2-max | run-1, run-2, run-3 |  | - | - | e92e7b0319c7 |
| A2 | 2026-12-15T17:43:35Z | 2026-12-15T19:40:38Z | fable-5.2-max | run-4, run-5, run-6 |  | - | - | e92e7b0319c7 |
| A3 | 2026-12-15T19:44:08Z | 2026-12-15T20:47:48Z | fable-5.2-max | run-7, run-8, run-9 |  | - | - | e92e7b0319c7 |
