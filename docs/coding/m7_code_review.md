# M7 — Code Review: Coding

- [Back to index](index.md)

## Scope

M7 adds a review phase between verification and completion. After the agent has built and tested its changes, it reviews them, and the task cannot be completed until that review is complete and free of errors.

The review answers three questions:

- **What changed?** The change is read from Git, not from what the agent reports.
- **Is the change verified?** The build result, the test result and the coverage of the changed code come from the current test run.
- **Is the change right?** A separate model invocation judges the change against the task requirements.

## Workflow

```text
Change → Build → Test (coverage captured) → Review → Complete
```

- The agent calls `review_code` after a successful `run_tests`, and `complete_task` after the review.
- Every change and every test run discards the earlier review, so a review always describes the state that was tested last.
- `complete_task` rejects completion while the review is absent, incomplete, stale or contains an error.
- The workflow instructions that the model receives name the review as a step of its own between the tests and completion. The gate does not depend on them: a model that skips the review is rejected by `complete_task` and told to review.

## Review pipeline

One review runs these stages in order. A stage that cannot run does not stop the others; it adds a reason that leaves the review incomplete.

1. Collect the change input from Git.
2. Run the deterministic checks on the recorded changes.
3. Bind the coverage of the current test run to the changed files.
4. Ask a separate model invocation for a substantive review.
5. Run the secondary analysis and attach a confidence level to each finding.
6. Produce the report.

## Change input

The change input is the evidence of what changed. It is collected from Git in four parts:

- commits made since the task baseline, which is the commit recorded before the first tool that can change files runs;
- staged changes;
- unstaged changes to tracked files;
- the content of untracked files that Git does not ignore.

Rules:

- The input is captured twice. If the two captures differ, the workspace changed during collection and the input is rejected.
- The input holds what changed and nothing that Git says beside it. Since D2 Git is asked to give no warning about line endings that it will convert. Such a warning stood among the changes, and for a file that has its committed content again Git gives it only once, so the two captures of one state differed.
- Completion captures the input again and compares it with the reviewed input. A difference means that the review is stale.
- The review stays incomplete when the baseline is unavailable, when a recorded change is ignored by Git or has an unknown location, when an untracked file is larger than 4 MiB, or when an untracked file is reached through a symbolic link.

## Deterministic checks

These checks need no model. They read the paths that the agent tools recorded as changed. The change analysis also reads the Git status and diff, and the code quality check parses the changed production files without compiling them. Most checks recognize the role of a file by naming convention, such as a folder for abstractions, models, factories or policies, or a path that marks tests. They point at a risk; they do not prove a defect.

| Area | Condition | Severity |
|------|-----------|----------|
| Change analysis | No change was recorded | Warning |
| | A change has an unknown location | Warning, and the review is incomplete |
| | Uncommitted changes remain | Info |
| | More than 500 lines were added | Warning |
| | Production files were deleted | Info |
| | One file has more than 200 changed lines | Info |
| Code quality | A method is longer than 100 lines, has more than 5 parameters, or has a cyclomatic complexity above 10 | Warning |
| | A class has more than 20 methods | Warning |
| | A class is longer than 300 lines | Info |
| | A catch block is empty | Error |
| | A numeric literal other than 0, 1 and -1 is used outside a constant or an enum | Info |
| | More than 10 production files changed | Warning |
| Test coverage | No test was executed | Error |
| | Fewer than 3 tests were executed | Info |
| | Production code changed and no test file changed | Warning |
| Architecture | More than 2 abstraction files changed together with implementation files | Warning |
| | The change spans more than 3 layers | Info |
| Regression risk | Abstraction or factory files changed | Warning |
| | Policy or model files changed | Info |
| | More than 5 production files changed and no test file changed | Warning |
| | More than 15 production files changed across more than 2 layers | Warning |
| Test effectiveness | Up to 3 changed production files have no matching test change | Info |
| | More than 3 changed production files have no matching test change | Warning |
| | Test files changed without a matching production change | Info |

When a test run produced no coverage that is bound to it, coverage reports found in the workspace are read instead. Line or branch coverage below 80% and a class without coverage are warnings; a package below 80% is information. These findings never complete a review.

## Coverage evidence

A test run started through `run_tests` collects coverage into a results directory of its own, so the reports of an earlier run cannot be mistaken for the current one. The directory lies outside of the workspace, among the temporary files, and is deleted when the run is over; the task keeps what was read from it.

- Coverage is accepted only when the change input is identical before and after the run, and every test assembly that executed tests reports exactly one coverage attachment inside that directory.
- The accepted reports are stored together with the change input of the run. A review uses them only when that input equals the input of the review and the tests passed.

Each changed production source file is then matched with the reports. Changed files come from the recorded changes and from every part of the change input, so a file that was changed outside the agent tools is included. Test files are excluded by their path.

A source file has the extension of C#, F# or Visual Basic, for the coverage, for the deterministic checks and for the completion of a task. The case of the extension has no meaning to a compiler. Before D2 a review compared it with case and passed over a file such as `Order.CS`, although the completion took it for a source.

| Situation of a changed production file | Result |
|----------------------------------------|--------|
| The reports list it and the run executed at least one of its lines | Accepted; its line data is given to the reviewer |
| The reports list coverable lines of it, but the run executed none | Review incomplete; the reason names the file |
| The reports do not list it and it declares executable code | Review incomplete |
| The reports do not list it and it is a C# file without executable code | Accepted; the file is named to the reviewer |

Hits are combined across all classes and all reports of the run. Coverage evidence above 1 MiB is rejected.

### Files without executable code

A coverage report cannot list a file that compiles to no coverable line, and no test can change that. Requiring an entry for such a file would block completion permanently, so it needs none. Whether a C# file is such a file is decided from its syntax alone:

- **No executable code:** enums, delegates, empty types, members without a body, constants, fields without an initializer, field-like events, using directives and assembly attributes.
- **Executable code:** every body of a method, constructor, operator or accessor, auto-implemented properties, initializers, primary constructors, positional records and top-level statements.
- **Not classified, and therefore treated as executable code:** invalid syntax and files with conditional compilation.

Files in other languages are never exempt.

### Paths

Coverage reports name source files as the compiler recorded them. When a directory above the workspace is a symbolic link or a junction, those paths lie below the physical location of the workspace. They are mapped back to the workspace before matching.

The agent tools, Git and the reports write the path of one file in their own ways. Since D2 a changed file, the reports about it and what an earlier message verified are found by the identity that M11 describes under [Which paths are one](m11_autonomous_software_engineering.md#which-paths-are-one). The case of a letter makes no difference where the file system finds one file by both names, also when Git still has the name that the file had before. Two files whose paths differ only in case are two files. Before, Windows and macOS took them for one, so the coverage of the one counted for the other as well.

## Independent substantive review

- A separate model invocation receives only the task requirements, the change input and the verification evidence: build and test results, their targets, the number of executed tests and the coverage evidence. Since M14 the evidence also names the calls that the host refused, and holds every search of the documentation that the author made, with what it returned. It does not receive the conversation in which the change was written.
- It returns a completeness flag and a list of findings, each with a severity, a category, a description and a location.
- A response that is truncated, empty, invalid or not marked complete leaves the review incomplete. Since M14 a review that its reviewer marks as incomplete is reported with what the reviewer found missing.
- Binary changes cannot be reviewed as text and leave the review incomplete.
- The reviewer is not invoked when the task requirements, the change input or the coverage evidence are unavailable.
- Independence is of context only. The invocation may use the same model and the same provider as the author.

## Secondary analysis and confidence

After the review, a second pass repeats part of the analysis with different heuristics and attaches to every finding the evidence that supports it and a confidence level: low, medium, high or verified.

- The second pass reports a production change without a test change, a file with more than 100 added lines, and a test run with fewer than 5 tests.
- Confidence grows with the kind of evidence, the precision of the location and the number of independent sources.
- A finding that another heuristic repeats, or that shares a file with another finding, is not treated as confirmed.
- This pass does not make the review independent. Only the separate model invocation does.

## Report

The report contains the findings, a summary that counts them by severity, the reasons for an incomplete review, and the change input that was reviewed. The tool output groups the findings by severity, most severe first.

## Completion gate

Completion requires all of the following:

- the build and the tests passed after the last change, on the same target, and at least one test was executed;
- a review exists, is complete and contains no error;
- the workspace still equals the reviewed change input;
- every recorded change belongs to the target that was built and tested.

Warnings and information do not block completion.

## Design decisions

- **Git is the source of truth for changes.** What the tools record can miss a change made by a command or outside the agent, so the change is read from Git, including untracked files.
- **Evidence belongs to one run.** Coverage is bound to the change input of the run that produced it. A stale or unrelated report cannot verify a change.
- **The gate fails closed.** A missing input, a failed analysis or a file that cannot be classified leaves the review incomplete instead of passing silently. Every reason is reported, and the agent can retry.
- **Only errors block.** The heuristics report warnings and information, so a naming convention cannot block a task. Among the deterministic checks only an empty catch block and a test run without tests are errors. The independent reviewer can report errors of its own.
- **The reviewer sees evidence, not reasoning.** A fresh context keeps the author's justification out of the review.
- **Exemptions follow the coverage collector.** The syntax rule for files without executable code lists exactly the constructs for which the collector reports no line. An end-to-end test compares the rule with a real report.

## Limitations

- The reviewer may be the same model as the author. Independence of provider or weights is not provided.
- Behavior with a real model provider is not validated. All tests use a scripted model.
- The deterministic checks depend on naming conventions and on the changes that the agent tools recorded.
- Coverage is checked per file. A changed file with one executed line passes, and its remaining line data is left to the reviewer.
- Projects must support the cross-platform coverage collector.
- A file in another language than C# always needs a coverage entry, even when it declares no executable code.
- Binary changes cannot be reviewed.
