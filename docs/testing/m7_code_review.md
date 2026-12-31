# M7 — Code Review: Testing

- [Back to index](index.md)

## Scope

The scenarios below describe what the tests of the review phase establish. They are written at three levels:

- **Rule scenarios** check one rule with prepared inputs.
- **Integration scenarios** run against a real Git repository.
- **End-to-end scenarios** use a real Git repository, a real build, the real test runner and the real coverage collector. Only the model is scripted.

How to run the tests and measure coverage is described in the [testing index](index.md).

## Completion gate

- Completion is rejected when the changes were not reviewed.
- Completion is rejected while the review is incomplete, and every reason is reported.
- Completion is rejected when the review contains an error. Errors are reported together with the reasons for an incomplete review.
- Completion is accepted when the review is complete and contains only warnings or information.
- Completion is rejected when the workspace differs from the reviewed change input, and when the reviewed input is missing or cannot be read again.
- A change made after a review discards that review.
- The workflow instructions for the model place the review between the tests and completion.

## Change input

- Staged changes, unstaged changes and the content of untracked files are captured separately.
- The task baseline is recorded before the first tool that can change files runs. A baseline that cannot be read is recorded as unavailable.
- The input is rejected when the baseline is unavailable, when a recorded change is ignored by Git or unknown, when the workspace or its commits change during collection, when Git fails or returns a malformed file list, when an untracked file is too large, and when an untracked file is reached through a link.
- A recorded change that Git knows and does not ignore is accepted.
- In a repository that converts line endings the changes hold no warning of Git, and a file that was written again with its committed content is no change and does not make the two captures differ.
- A review whose change input cannot be collected is incomplete and names the reason.

## Deterministic checks

- **Change analysis:** no recorded change, a change with an unknown location and uncommitted changes are reported. A failing Git status or diff analysis leaves the review incomplete while the other checks still run. A workspace that is not a Git repository skips the Git checks.
- **Diff parsing:** added, modified, deleted, renamed and copied files, several hunks, several files, an empty diff, binary files, malformed headers and a failing Git command.
- **Code quality:** long methods, long parameter lists, high complexity, large classes, empty catch blocks and unnamed numeric literals are reported. Constants, enum values and common numbers are not. Missing files and invalid code do not break the analysis; an unreadable file does.
- **Coverage reports in the workspace:** low line coverage, low branch coverage, a package with low coverage and a class without coverage are reported. High coverage is not. Missing, invalid and empty reports are handled, and numbers are read independently of the current culture.
- **Architecture and regression risk:** changed abstractions, factories, policies and models, abstractions changed together with implementations, many changed layers, and many production files without tests are reported. Many files in one layer produce no cross-layer finding.
- **Test effectiveness:** production changes without a matching test change are reported for few and for many files, as are test-only changes and tests that match no changed production file. A matching test change produces no finding.
- **Test execution:** a run without executed tests is an error. Failed tests skip the coverage analysis.

## Coverage evidence

- Coverage is recorded only for the changes that the test run executed. A difference in staged, unstaged, committed or untracked changes makes it stale.
- Every run that executed tests needs one coverage attachment. An unrelated report is not substituted for a missing attachment, and unreliable coverage is rejected.
- Coverage is unavailable without a report, after failed tests, for an invalid report, for invalid totals, for a class entry without line data, and when the evidence is too large.
- A changed production file that the reports do not list leaves the review incomplete. This includes a file that only Git reveals and an untracked file.
- Paths with spaces, quotes, escape sequences and non-ASCII characters in the Git diff are matched.
- A changed production file whose listed lines were not executed leaves the review incomplete, for zero, malformed, negative and missing hit counts. The reason names only the files that were not executed.
- A file whose extension is written in capitals, such as `Order.CS`, is a source file like every other one: without an executed line it leaves the review incomplete, with declarations alone it needs no coverage, and a change of it without a test is reported.
- Hits are combined across the classes of a file and across the reports of a run. An entry without coverable lines is not blocked.
- A report that names the physical path of a workspace reached through a link is matched. A workspace that no longer exists does not break the evaluation.
- Of two changed files whose paths differ only in the case of a letter, the reason names the one that no test executed. When Git or an earlier message wrote the path of a file in another case than the report, the file is found exactly where the file system finds it.

## Files without executable code

- Changed C# files that declare no executable code need no coverage entry and are named to the reviewer.
- No file is named when every changed file is covered.
- A file that may declare executable code stays blocked, even next to a file that needs no coverage. This holds for a file with executable code, with invalid syntax or with conditional compilation, and for F# and Visual Basic files.
- No executable code is reported for empty files, using directives, assembly attributes, enums, delegates, interfaces, empty types, constants, fields without initializers, field-like events, and abstract, extern and partial members without a body.
- Executable code is reported for bodies of methods, constructors, operators and accessors, auto-implemented properties, initializers, primary constructors, positional records, top-level statements, invalid syntax and conditional compilation.

## Independent review

- The reviewer receives the task requirements, the changes and the verification evidence in a fresh context, and its findings are added to the report.
- A review without a separate reviewer is incomplete, and a failing reviewer leaves it incomplete.
- Binary changes are rejected.
- A truncated, empty, invalid or incomplete response is rejected.

## Secondary analysis and confidence

- Confidence is low without evidence and rises with static analysis, several sources, verification and a precise location.
- Every finding of a review receives a confidence level. Without the secondary analysis the default level is used.
- The second pass adds its own findings, such as a large addition.
- A repeated heuristic, a different finding at the same location, and a description that merely contains another do not count as confirmation.
- A failing analyzer in the second pass is reported, and cancellation stops it.
- Locations with a line number, without one, with an invalid one, and empty locations are handled.

## Review report

- The review is stored for the completion gate.
- The output shows the summary, the reasons for an incomplete review, and the findings grouped by severity.
- The summary counts the findings by severity.

## End-to-end scenarios

- **Review and completion of a real change.** A failing test is repaired, and the change is built, tested with coverage, reviewed and completed. On the way, completion is rejected without coverage evidence, when the reviewer does not declare its review complete, when the reviewer reports an error, and when the workspace changes after the review.
- **Changed code that the tests never load.** A production file is added outside the agent tools in a project that the tested target does not reference. The real report does not list it, so the review is incomplete, completion is rejected for that reason alone, and the reviewer is not invoked. After a real test covers the file, completion is accepted.
- **Changed code that no test executes.** A production file is added outside the agent tools to the tested assembly. The real report lists it without an executed line, so completion is rejected and the reason names the file. After a real test executes it, completion is accepted.
- **Changes without executable code.** Files that contain only declarations are added outside the agent tools. The real report lists none of them, the review completes, the reviewer is told which files needed no coverage, and completion is accepted.
- **The whole agent loop.** The agent is assembled exactly as in production, with the real tools, analysis, completion criteria and build evaluation, and a scripted model drives it through a change. An attempt to complete before the review is rejected inside the loop. The review then invokes the reviewer with a fresh context, and the task completes.

## Coverage

- Line coverage: 100%
- Branch coverage: 100%

The coverage gate in CI fails below these values.
