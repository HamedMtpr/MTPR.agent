# M11 — Autonomous Software Engineering: Coding

- [Back to index](index.md)

## Scope

M11 lets the agent work on engineering tasks instead of single coding tasks: work that spans several files and many iterations, and that has to show more than a successful build and test run. The coding agent of M5 to M10 stays as it is. An engineering task adds four things to it:

- **A kind** that names the engineering work: a feature, a refactoring, a bug fix, a regression fix, test generation, a migration or a dependency upgrade. The kind selects the workflow that the agent follows and the evidence that completion needs.
- **Evidence** that the tools record while the agent works: which tests ran and which failed, which packages changed, what the plan and the progress notes say. Completion is decided on this evidence, never on what the model says.
- **Tools** for the work of an engineer: edits of a part of a file, moving and deleting files, the history of the code, the uses of a name, the code that no test executes, the packages of the workspace and the description of a pull request.
- **A checkpoint** that keeps the state of the task after every iteration. A task that was interrupted, or that reached a limit, is continued by a later run.

| Roadmap capability | Design |
|--------------------|--------|
| Multi-file feature implementation | A workflow that plans the feature as steps in dependency order, exact edits of parts of files, and a completion that needs every step of the plan to be done; see [Kinds of tasks](#kinds-of-tasks) and [Changing files](#changing-files) |
| Refactoring | The tests from before the first change as a baseline, the uses of a name, moving and deleting files, and a completion that loses no test; see [Baseline](#baseline) |
| Bug investigation | Reproduction first: a test must fail during the task and pass afterwards, in this order and with a change in between. It has to be the same test and not another one of its name, and the cause must be recorded. Filtered test runs and the history of the code support the search; see [Reproduction](#reproduction) and [Investigating](#investigating) |
| Regression fixing | The evidence of a bug fix, and the history tools that find the change that broke the behavior |
| Test generation | The lines that the last test run did not execute, and a completion that needs more tests than the baseline; see [Untested code](#untested-code) |
| Migration assistance | A plan with one step per project in dependency order, a baseline, and the packages of the workspace |
| Dependency upgrades | The packages with their versions and the files that define them, a version change in place that is recorded, and a baseline; see [Packages](#packages) |
| Pull request preparation | A branch for the task, and a description that is composed from the evidence of the task and from Git; see [Pull request](#pull-request) |
| Long-running tasks | A limit on the conversation that shortens old messages, progress notes that outlive the conversation, and continuation after a limit; see [Long-running tasks](#long-running-tasks) |
| Task checkpoints | The state of the task in a file after every iteration, and a new run that continues from it; see [Checkpoints](#checkpoints) |

## Concepts

- **Engineering task**: a description, a kind, an optional target and an identifier. The identifier names the checkpoint of the task; one is created when the host gives none.
- **Kind**: the kind of engineering work. The host names it. The agent does not guess it from the description.
- **Target**: the solution or project that is built and tested for the task. Without one the task works on the whole workspace.
- **Evidence**: what the tools recorded about the task while it was worked on.
- **Baseline**: the run of every test of the target from before the first change of the task.
- **Progress notes**: what the agent writes down about what it did, what it found out and what remains.
- **Checkpoint**: the saved state of a task, enough to continue it without the conversation of the earlier run.

## Kinds of tasks

| Kind | The workflow tells the agent to | Completion also needs |
|------|---------------------------------|-----------------------|
| General | — | — |
| Feature | Find the place of the feature, plan it as small steps in dependency order, and implement one step at a time together with its tests | A plan whose steps are all done |
| Refactoring | Find every use of what changes, change the structure in small steps and build after each one | A baseline of passing tests, and a run of the same tests after the last change that passes with at least as many tests |
| Bug fix | Reproduce the bug with a failing test first, find the cause and record it, and fix the cause with the smallest change | A test that failed during the task, then a change, and then a run of every test in which the same test passes and which no failure follows; and progress notes |
| Regression fix | Reproduce it, find the change that broke it in the history, and fix the cause without undoing what that change was made for | The same as for a bug fix |
| Test generation | Find what is not tested, write tests for behavior, and leave production code alone | A baseline of passing tests, and a run of the same tests after the last change with more tests |
| Migration | Take stock of what has to move, plan one step per project in dependency order, and migrate one step at a time | A plan whose steps are all done, and what a refactoring needs |
| Dependency upgrade | List the packages, change one package at a time, and adapt the code to what the new version breaks | A version change that the package tool recorded and that is still there, and what a refactoring needs |

- The workflow of the kind is added to the instructions of the run. It follows the coding workflow of M5 and precedes the knowledge of M10 and the context of the extensions. A general task gets no workflow, so its instructions are those of a coding task.
- The evidence is required in addition to the criteria of M5 and M7: a successful build, a successful test run, a review, and a target that covers the changes. The completion tool and the final answer use the same check, so the agent learns what is missing as soon as it asks.
- A workflow names knowledge tools of M10. An agent without knowledge does not have them, so every workflow ends with the rule that a tool that is not listed is not available, and that text search takes its place.

## Evidence

- **The tools write the evidence.** A test run, a changed file, a changed package version and a prepared pull request are recorded by the tool that did the work. The model can record a plan and progress notes, and nothing else.
- **Test runs.** Every test run of the task is kept in the order in which it happened, with the number of changes that the task had made when the run started, its target, its filter, whether it passed, the number of executed tests, and the failed tests with their names and with what tells each of them from every other test. A run before the first change that executed every test of its target is a baseline.
- **Names of tests.** The names come from the result files that the test runner writes, which name every test with its outcome and name a theory with its arguments, as far as the runner shows them. A name is there to be read. It does not say which test it stands for; see [Which test a result belongs to](#which-test-a-result-belongs-to). Without result files the names of the failed tests are read from the output. A run keeps at most 200 failed tests.
- **The code as it is now.** A change discards the build, test and review results, as in M5. It does not discard the evidence: the runs before the change stay part of the task, but only the runs of every test since the last change describe the code as it is now. A filtered run verifies nothing, and for a fix its failure counts all the same; see [Reproduction](#reproduction).

### Baseline

A refactoring, a migration, a dependency upgrade and test generation start from tests that pass. Without them the task cannot show what it kept working.

- **Before the first iteration.** The tests of the target run before the model is asked anything. The run goes through the test tool like every other test run: the user approves it, coverage is collected, and the run is recorded.
- **Tests that do not pass.** The task is not started when a test fails, when the user denies the run, or when no test ran. It ends as failed with the output of the test run. The outcome is saved, and the task can be continued after the tests were repaired; the baseline is then tried again.
- **Without the first run.** A host can turn the run off. The agent then has to run every test before its first change itself. A baseline cannot be established after a change, so a task without one cannot be completed.
- **Comparison.** At completion the baseline is compared with the latest run of the same target since the last change. Only a run of the same tests can be compared, and only a run since the last change describes the code as it is now. That run must pass. It must execute at least as many tests as the baseline, and more for test generation.
- **Another target.** The criteria of M5 can require a build and a test run of a project. A later run of another target does not replace the comparison, so both requirements can be met.
- **Writing a target.** A run is one of the same target when both targets name one project or solution, however they are written; see [Which paths are one](#which-paths-are-one).

### Which paths are one

A target, a changed file and a source that MSBuild compiles are paths, and several hands write them: the model, the host, MSBuild and a solution. Since D2 one rule says which place of the workspace a path names, and `PathIdentity` holds it. The comparison with the baseline, the completion criteria of M5 and `verify_change` of M17 ask it, so two targets that are one for one of them are one for all of them.

- **The way of writing does not count.** A leading `./`, a doubled separator, a backslash, `a/../b` and the full path of a file in the workspace are ways to write one path, also when no file has it. On Windows the short name of a file or a directory that exists, such as `ALONGD~1`, is one as well. So a difference in the writing alone never asks for a second test run.
- **The file system decides about the case of letters.** `tests/App.Tests.csproj` and `TESTS/App.Tests.csproj` are one project where the file system finds one file by both paths, and two projects where it keeps two files. Before D2 they were always one, so on Linux the tests of the one could stand for the baseline of the other. The directory is asked and not the operating system: macOS has drives of both kinds, and on Windows and Linux a single directory can differ from the rest of its drive. A name that finds nothing is compared letter by letter.
- **What is recorded.** The build tool and the test tool find the project before their command runs. The command gets it, and the session keeps it, relative to the workspace and with every name in the way in which its directory keeps it. So the command, the evidence and the messages name one path. The tools that change files record a changed file in the same way, before the call can take the file away.
- **No target is a target of its own.** An empty target stands for what the command finds in the root of the workspace. It is not the same target as the only solution there, because the command finds something else as soon as a second one lies next to it.
- **A link is a place of its own.** MSBuild finds what a project refers to from the path that it was given, so the project behind a link can be another build.
- **Earlier checkpoints.** A checkpoint that was written before this rule holds its targets as the model wrote them. They are compared by the same rule, so a continued task keeps its baseline.
- **In doubt, two.** Without the root of the workspace nobody can ask its file system, and `EngineeringCompletionCriteria` and `VerifyChangeTool` take targets whose letters differ in case for two. A host that creates one of them itself passes the root. The same holds for a directory that nobody may list. The agent is then asked to test the target once more, and no run of another project counts.

### Which test a result belongs to

The name that a test runner displays does not name one test. xUnit cuts a long argument off after 50 characters, so the rows of a theory that differ only behind that place have one name. Two test methods can be given one display name, and MSTest and NUnit show the name of the method without its class. Until D2 the evidence compared these names, so a test that passed could stand for another one that had failed.

Since D2 `TestIdentity` says which test a result belongs to, and `TrxTestDefinitions` reads it from the definitions of the result file. The name is one part of it, and two results belong to one test only when all four parts are equal:

| Part | Says |
|------|------|
| `Assembly` | The path of the test assembly relative to the workspace. It tells the projects of a solution apart, and the target frameworks of a project |
| `Method` | The test method behind the full name of its class |
| `Name` | The name that the runner displays |
| `Case` | The identifier that the test framework gave to one case of the method, such as a row of a theory. It is empty for a method that is the test, and where the framework tells the cases apart by their names alone |

- **What stays the same.** The identity is that of the test and not that of a run. It is the same after another build, in a filtered run and in a run of every test, and when a solution is tested instead of one of its projects. So a bug can be reproduced with a filter in one project and be fixed in a run of the whole solution.
- **Rows that are found while the theory runs.** A theory whose data cannot be listed before gives all its rows the identifier of the method. There the name tells the rows apart, and a row whose name is cut off has no identity.
- **What has none.** A result has no identity when the file does not define its test completely, when several results of one run share everything that is known about them, and when it sums up the rows of a method, as MSTest reports them. The failed tests that are read from the output have names alone. Such a test is still named to the model, and it proves nothing.
- **How far it holds.** The identity is as good as what the runner reports. xUnit v3 computes the identifier of a case from the full path of the assembly and from the test collection, so the rows of a theory are other cases after the workspace was moved and after the class got another collection. A test method without arguments does not depend on that. The path is the one by which the command found the project. Without a target the command looks in the current directory, which Linux and macOS name without the links that lead to it. So in a workspace that is opened through a link, the rows of a run without a target are other cases than those of a run with one.

### Reproduction

- A bug counts as reproduced when a test failed during the task, in a run of every test or in a filtered run.
- It counts as fixed when three steps follow each other: one of those tests fails, the task changes the content of a file, and the same test passes in the latest run of every test since the last change. A call that changed nothing is no such step; see [What counts as a change](m5_autonomous_coding.md#what-counts-as-a-change). A test that failed with the code that is there now was not fixed by what was tried in between. It has to be [the same test](#which-test-a-result-belongs-to): the reproducing test has to stay and has to pass, and another test of its name does not stand for it.
- A test run that does not name its tests cannot show this, so the fix is rejected until a run reports the names.
- When only the name of a failed test is found among the tests that passed, the fix is rejected as well. The reason names the test and says what helps: to put a test case back that was changed or removed, or to reproduce the bug again, without the fix and then with it, both times with the same target.
- The cause has to be recorded in the progress notes. A fix without a known cause is a change that made a test pass.

Until D2 the order of the runs did not count. A filtered run does not replace the run of every test, so a test that passed among all the others and failed alone afterwards stood in the record as one that failed and as one that passes, and it counted as fixed. Now the order decides, for a bug fix and for a regression fix:

| The runs of the task | The fix is |
|----------------------|------------|
| The test fails, a change, every test passes | Accepted |
| Every test passes, the test fails | Rejected: the success is older than the failure |
| The test fails, a change, every test passes, the test fails | Rejected: it failed again |
| The test fails, a change, every test passes, the test fails, a change, every test passes | Accepted |
| The test fails, a change, the test passes in a filtered run | Rejected: every test has to run |
| The test fails, a change, every test passes, the test passes in a filtered run | Accepted |
| The test fails, every test passes | Rejected: nothing was changed in between |
| The test fails, a file is written again with the content that it has, every test passes | Rejected: nothing was changed in between |
| The test fails, a change, the change is taken back, every test passes | Rejected: the code is the code of the failure |
| The test fails, a change, the test fails, the change is taken back, every test passes | Rejected: the code is the code of the first failure |
| The test fails with the fix, every test passes, the fix is taken out, the test fails, the fix is put back, every test passes | Accepted |

- **The last failure counts.** The success of a test proves something only when the run of every test came after the last failure of this test. Each of two tests with one name has an order of its own. When a later run knows a failed test by its name alone, every test of this name is in doubt.
- **No failure may follow the run of every test.** One of another test is enough to reject the fix, because the last thing that the task saw is a failure. The reason names what failed, and asks to fix the cause and to run every test again.
- **What a filtered run takes back.** When it passes, it takes nothing back and proves nothing. Neither does a filter that matches no test, or a run that ends without naming a failed test. When a test fails in it, the result of the run of every test stays as it is, and only the conclusion from it changes.
- **Something has to change between the failure and the success.** A test that fails and then passes with the same code was not fixed. Its result depends on something else, such as the order of the tests or a state that another test leaves behind, and running every test once more does not end that. The content of the files says whether something changed, and neither the success of a tool nor the number of its calls. A command that changed nothing, a file that was written again with the content that it has, and a change that was taken back leave the code of the failure. Every failure counts here and not only the last one: when the test failed with an attempt as well and the attempt was taken back, the first failure belongs to the code that is there now. One test that passes because of a change is enough, so another one that failed for a moment does not stop the task.
- **A fix that came first.** When the fix was there before its test failed, the reason says how to show what it does: take it out, run the test so that it fails, put it back, and run every test. Every test has to have passed with the fix before it is taken out. Until then the test failed with the fix and without it, and nothing tells the fix from an attempt that did not help.

### Plan, package versions and pull request

- A feature and a migration need a plan, and every step of it has to be done. A step that is no longer needed is removed from the plan.
- A dependency upgrade needs a version change that the package tool recorded. A version that was changed by editing the file is a change like any other and is not an upgrade. Since D2 the upgrade also has to be there in the end: when the files that define the versions have their old content again, nothing is upgraded, although the tool recorded the change. The reason says how to get on, also after another tool changed the version, and when the version is written in a way that the package tool cannot change.
- A host can require a prepared pull request for every task. It is checked last, because a pull request is only prepared for changes that are verified.

## Tools

| Tool | Does |
|------|------|
| `edit_file` | Replaces exact parts of a text file |
| `move_file` | Moves or renames a file |
| `delete_file` | Deletes a file |
| `run_tests` | Now also runs the tests that match a filter |
| `git` | Now also shows a commit, names the commit of every line of a file, compares with a revision, and creates a branch |
| `find_references` | Lists where a name is declared and used |
| `find_untested_code` | Lists the code that the last test run did not execute |
| `list_packages` | Lists the packages with their versions and the files that define them |
| `update_package` | Changes the version of a package where it is defined |
| `record_progress` | Replaces the progress notes of the task |
| `prepare_pull_request` | Composes the title and the description of a pull request |

The three file tools belong to the built-in tools of M2. `find_references` is a knowledge tool of M10 and exists when the host passes the knowledge of the workspace. The other new tools belong to the coding tools of M5, so a coding task has them as well.

`find_references`, `find_untested_code`, `list_packages` and `update_package` take a path that narrows them to a file or a directory. Since D2 every way to write the path is accepted that finds this file or directory, with a separator at its end as well, and another directory whose name differs only in case is left out where the file system keeps two.

### Commands that the tools run

M5 starts every command with settings that keep build servers from outliving the build. A command now also starts with profiling switched off, for .NET, for .NET Framework and for notification profilers.

- **Why.** A profiler is attached to a process through its environment, and a command inherits the environment of the agent. A coverage tool or a profiler that watches the agent would be loaded into every build, compiler and test process of the workspace as well.
- **What it prevents.** There the profiler measures nothing of the agent. It makes these processes several times slower, and an engineering task runs many of them, so a build or a test run could exceed the time limit of its command.
- **What stays possible.** A command that attaches a profiler to the processes that it starts sets the switch for them itself and is not affected.

## Changing files

- **Exact text.** An edit replaces a text that occurs exactly once in the file. A text that is missing or that occurs several times is rejected with the number of occurrences, unless the edit asks for every occurrence. The model has to read what it changes, and a wrong edit fails instead of changing another place.
- **All or nothing.** A call can contain several edits of one file. They are applied in their order to the result of the edit before, and the file is written only when every edit could be applied.
- **The form of the file.** A file with Windows line endings is matched and changed with its own line endings, although the model writes line feeds. A byte order mark is kept. A file that is not UTF-8 text is rejected.
- **The form of a file that is replaced.** Since D2 `write_file` keeps the byte order mark and the line endings of a file that exists as well. The lines that the model writes get the line ending that most lines of the file have, and the result says so when the model wrote another one. Windows line endings that the model writes into a file with line feeds are kept as they are, because a model writes them only on purpose. To give a file line feeds in the place of Windows line endings, use a command, or delete the file and write it again.
- **Moving and deleting.** A move never overwrites an existing file and creates missing directories. Only files are deleted, never directories. What refers to a moved file, such as a namespace, is not changed.
- **Approval and tracking.** Every change needs the approval of the user. It is recorded as a change of the task, which discards the build, test and review results. A move records both paths. Since D2 a file has one path in the record, however the calls write it; see [Which paths are one](#which-paths-are-one).
- **A call that changes nothing.** Since D2 a write or an edit that leaves the text of the file as it is succeeds without asking the user and without writing the file, and its result says that nothing changed. The text of a file with Windows line endings is also the same when the model writes its lines with line feeds. The build, test and review results stay, and the call is no change of the task. A call that names a directory instead of a file is refused before the user is asked. It keeps the results as well, and so does a move that is not possible.

### Changes that the target verifies

M5 requires that the build and test target covers every changed path. M11 changes files in ways that this rule did not know:

- **A deleted or moved source file** is not compiled any more, so it is in no compile item of the target. Its removal is verified by a target that still builds the project that owned the file.
- **A file of a referenced project**, such as its project file with a package version, is verified by a target that compiles the sources of that project.
- **A file that projects inherit**, `Directory.Build.props`, `Directory.Build.targets` or `Directory.Packages.props`, is verified by a target with a project in or below the folder of the file. MSBuild imports these files into every such project.

Since D2 the changed paths, the sources of the target and the projects of a solution are compared by [the place that they name](#which-paths-are-one). A file is found among the sources of the target however the call that changed it wrote its path, and a target does not verify another file whose path differs from that of a source only in case. A source from outside the workspace, such as one that a package brings into the compilation, belongs to no project of the workspace. Before D2 it counted as a source of a project in the root, and a source on another drive ended the check with an error.

## Investigating

- **Filtered test runs.** A test filter runs single tests, for example the one that reproduces a bug. The run is kept as evidence with the names of its tests. It verifies nothing: the test result of the task stays as it was, and no coverage is collected. A test that fails in it is not fixed, whatever the run of every test said before; see [Reproduction](#reproduction). Since D2 a filter that holds a double quote, or that starts with `@` or a hyphen, is refused before the user is asked: the command line of .NET would read other properties of the build, a file of options or an option in it, and a property of the build can run any command.
- **History.** The log and the diff accept a revision or a range. A commit is shown as a summary of its files, or in full for the paths that are named. The blame of a file names the commit of every line, for a range of lines and for an earlier revision when asked. These operations only read, so they need no approval and keep the build and test results. A revision is checked before it is passed on, so that it cannot be read as an option.
- **References.** The places where a name is declared and used are found in the syntax of the C# files. Each place has its role: declaration, call, creation, use as a type, or other use. It also has the member that contains it and its source line. Names in the references of documentation comments are found as well; comments and strings are not searched. The files are read on every query, as the indexes of M10 are, and only a file that contains the name is parsed. Declarations come first, and production code comes before test code.

## Untested code

- The review of M7 already needs the coverage of the test run. The same reports answer where tests are missing.
- For every file the result names how many of its executable lines no test executed, as ranges of lines, and the executed lines with a condition of which not every outcome was taken. The least tested files come first.
- A range ends only at an executed line. The lines between two reported lines are braces, comments and declarations, so they belong to the same gap.
- Several reports and several types can describe one file. A line counts as executed when any of them executed it.
- A report names a file relative to one of its source directories or by its full path. The path is resolved to a file of the workspace, also when the compiler recorded the physical location of a workspace that is reached through a link. Files outside the workspace and test code are left out. Two reports that write the path of a file in two ways describe one file, and two files whose paths differ only in case stay two where the file system keeps them apart.
- The coverage belongs to the code as it is. Without a passing run of every test since the last change the tool says that such a run is needed.

## Packages

- **Listing.** Every package is listed with its versions and the files that define them: project files, files with central versions and other MSBuild files that projects import. A reference without a version is listed with the projects that use it. A version that is the value of a property is shown as it is written.
- **Changing a version.** The version is changed in every file that defines it, or only below a path. Only the version itself is rewritten, so the file keeps its formatting, its line endings and its byte order mark.
- **Where a version is written.** As an attribute, as an override of a central version, or as a child element in the form of older projects.
- **A version in a property.** A workspace can write a version once, as the value of an MSBuild property, and refer to it, such as with `$(SerilogVersion)`. Since D2 the version is then changed where the property is set. Every package with this property is upgraded together with it, so the question to the user, the result and the record name all of them. A path says which files may change. When the property is set outside of it, nothing is changed, and the agent is told where it is set and to repeat the call without the path. Before D2 such a version was left alone. The agent had to edit the property, which records no upgrade, so a dependency upgrade could not be completed there.
- **How a property is followed.** The files are read and not evaluated, so conditions and imports are not followed: the version is changed at every place outside a target that sets the property. Only the properties of another project are left out, because no project sees what another one sets.
- **What is left alone.** A version that only contains a property, such as `$(Major).0.1`, is not changed, and neither is one whose property is set by no file of the workspace or to the value of another property. The result says so. It sends the agent to the edit tool, and for a task that has to record the upgrade it says to write the present version in plain text first. When a version is written in a form that cannot be changed in place, such as inside a comment or behind a condition, no file is changed and the agent is sent to the edit tool.
- **Validation.** The new version has to be a version or a version range. An expression is rejected.
- **Approval and record.** The user approves once and sees the package, the versions and the files. The change is recorded with the package and its versions before and after. This record is the evidence of an upgrade, as long as the files that define the versions do not get their old content back.
- **No package source.** The tool does not ask which versions exist. The build shows whether a version can be restored and whether the code works with it.

## Pull request

- **Branch.** The agent creates a branch for the task and switches to it after the user approved. The commit and the files stay as they are, so nothing has to be verified again. Staging and committing are the Git operations of M6.
- **Description.** The agent gives a title and a summary of what changed and why. Everything else is added from the evidence of the task and from Git: the task and its kind, the branch, the commits since the first change, the changed files with what happened to them, the size of the change, the plan, the results of the build and the tests, the tests that failed in a filtered run after every test had passed, what failed in another run with the same code, such as that of another project, the baseline, the tests that failed during the task and pass now because of a change, each of them [the same test](#which-test-a-result-belongs-to) both times and with its success after its last failure, the tests that failed and passed with the same code, the package upgrades that are still there, the result of the review and the progress notes.
- **Verified changes only.** A description is prepared when the task changed something, the build and the tests passed since the last change, and the commit from before the first change is known.
- **Uncommitted work.** When files have changes that are not committed, the description says so.
- **Kept with the task.** The description is kept with the task and in its checkpoint. A later change and a later run of every test discard it, because it would describe another state. Since D2 a test that fails in a filtered run discards it as well, so a description always names the failures that are known.
- **Nothing leaves the machine.** Nothing is pushed and no pull request is opened. The host decides what happens with the description.

## Long-running tasks

- **Iterations.** The limit on iterations is a setting of the host, as before. An engineering task usually needs more than the default.
- **Conversation.** A host can limit the characters of the instructions and the conversation. Before a model call that would exceed the limit, the oldest long messages are shortened to their first 300 characters and a note that says how much was removed. The instructions, the task and the four latest messages are kept in full, and a message is shortened once.
- **Nothing is summarized.** The shortening is deterministic and needs no model call. What a shortened message said can be read again with a tool.
- **Progress notes.** The agent replaces its notes as the task proceeds, up to 4,000 characters. They are what remains when the conversation is shortened or gone: they are part of the checkpoint and of the pull request description.
- **After a limit.** A task that used its iterations is not lost. It is continued from its checkpoint.

## Checkpoints

- **Content.** The identifier, the description, the kind and the target of the task, how the latest run ended, the number of runs and iterations, the plan, the progress notes, the changed paths, the commit from before the first change, the test runs, the package upgrades and the pull request.
- **When it is saved.** When the task starts, so that a task that is interrupted at once can be continued. After every iteration. At the end of a run with its outcome, also when the run was cancelled.
- **Failures.** A checkpoint that cannot be written during a run is logged. It never stops the work and never changes the outcome. Only the first checkpoint is required: a task whose state cannot be saved at all is not started.
- **Storage.** One JSON file per task in a directory that the host names. A file is replaced as a whole through a temporary file, so an interrupted write leaves the earlier checkpoint.
- **Outside the workspace.** A checkpoint directory inside the workspace is rejected, as the memory file of M10 is. Every file of the workspace is part of the changes of a task.

```json
{
  "version": 1,
  "task": {
    "id": "discount-bug",
    "description": "Two items of 100 with a discount of 10 percent cost 160. They must cost 180.",
    "kind": "BugFix",
    "target": "tests/App.Tests.csproj",
    "status": "IterationLimitReached",
    "summary": "Stopped after 5 iterations without completing the task.",
    "runs": 1,
    "iterations": 5,
    "createdAt": "2026-12-08T09:00:00+00:00",
    "updatedAt": "2026-12-08T09:04:10+00:00",
    "plan": [
      { "description": "Reproduce the bug", "status": "Done" },
      { "description": "Fix the cause", "status": "Pending" }
    ],
    "progressNotes": "PriceCalculator.Total subtracts the discount twice.",
    "changedPaths": [ "tests/PriceCalculatorTests.cs" ],
    "reviewBaseCommit": "5f2c1d0a9b8e7f6a5d4c3b2a1908f7e6d5c4b3a2",
    "testRuns": [
      {
        "changesBefore": 1,
        "target": "tests/App.Tests.csproj",
        "filter": "FullyQualifiedName~Total_Should_ApplyTheDiscountOnce",
        "succeeded": false,
        "testCount": 1,
        "failedTests": [ "App.Tests.PriceCalculatorTests.Total_Should_ApplyTheDiscountOnce" ],
        "failedIdentities": [
          {
            "assembly": "tests/bin/Debug/net10.0/App.Tests.dll",
            "method": "App.Tests.PriceCalculatorTests.Total_Should_ApplyTheDiscountOnce",
            "name": "App.Tests.PriceCalculatorTests.Total_Should_ApplyTheDiscountOnce",
            "case": ""
          }
        ]
      }
    ],
    "packageUpgrades": [],
    "pullRequest": null
  }
}
```

### Continuing a task

- **What is restored.** The plan, the progress notes, the changed paths, the commit from before the first change, the test runs and the package upgrades. The evidence of the earlier runs counts: a test that failed in the first run can be the test that passes in the second. The test runs keep their order, and no success of the earlier run comes back, so every failure needs a run of every test after it. Nobody watched the files between the two runs, so what failed in the earlier one can have been fixed since, and the new run does not have to change something first. A checkpoint that was written before D2 kept the names of its failed tests alone. It is read as before and nothing is made up about which tests they were, so completion asks to reproduce the bug once more.
- **What is not restored.** The build, test and review results, the passed tests and the pull request. The files may have changed since the earlier run, so they are established again. The conversation is not kept at all.
- **The new run.** Its task is the original description. Its instructions say that the task is continued, how the earlier run ended, and what it left: the plan, the notes, the changed files, the tests that failed and the changed package versions. They advise to look at the state of the files before continuing.
- **Counting.** The checkpoint counts the runs of the task and adds up their iterations.
- **Baseline.** A continued task keeps the baseline of its first run. When the earlier run stopped before the baseline and changed nothing, the baseline is established now.
- **Rules.** A new task cannot use the identifier of a task that has a checkpoint. A task that is complete cannot be continued. A checkpoint that cannot be understood stops the continuation and is left as it is. A runner works on one task: another task, and the continuation of a task, need a new runner.
- **The files are not part of it.** A checkpoint describes the task, not the workspace. The files are where the earlier run left them, and nothing is rolled back.

## Observability

| Event | When |
|-------|------|
| `TaskStarted` | An engineering task started; the message names its identifier and its kind |
| `TaskResumed` | A task was continued from its checkpoint |
| `BaselineCompleted` | The tests ran before the first change; the message says how many passed, or that they did not pass |
| `CheckpointSaved` | The state of the task was saved at the end of a run |
| `CheckpointFailed` | The state of the task could not be saved |
| `ConversationCompacted` | Earlier messages were shortened; the message gives their number and the limit |

The saves after the iterations are not logged one by one, only their failures. The calls of the new tools appear in the log like all other tool calls.

## Composition

The host creates a runner for one task and gives it the task:

```csharp
var runner = AgentRunnerFactory.CreateForEngineering(
    languageModel, workspaceRoot, commandRunner, commandPolicy, approvalService, logger,
    new AgentOptions(model, maxIterations: 60, maxConversationCharacters: 200_000),
    new EngineeringOptions(checkpointDirectory, requirePullRequest: true),
    extensions, knowledge);

var result = await runner.RunAsync(
    new EngineeringTask(
        "Orders with a discount get the wrong total.",
        EngineeringTaskKind.BugFix,
        target: "tests/Shop.Tests/Shop.Tests.csproj",
        id: "discount-bug"),
    cancellationToken);
```

A task that did not complete is continued by a new runner, also in another process. The checkpoint of a finished task holds the pull request:

```csharp
var result = await AgentRunnerFactory
    .CreateForEngineering(languageModel, workspaceRoot, commandRunner, commandPolicy, approvalService, logger, options, engineeringOptions)
    .ResumeAsync("discount-bug", cancellationToken);

var checkpoint = await new FileTaskCheckpointStore(checkpointDirectory).FindAsync("discount-bug", cancellationToken);
```

- The runner is the coding runner of M5 with the engineering parts added: the criteria are wrapped by the evidence of the kind, the workflow is the first context of the instructions, and the checkpoint is saved by the agent loop.
- The agent loop accepts a checkpointer. It calls it after every iteration and at the end of the run, without the cancellation of the run.
- The new coding tools are registered after the coding tools of M5 and before the knowledge tools. The package tool is tracked like the tools of extensions: its path limits where the version changes, so its changes are found in the workspace. Like the file tools, and unlike a command, it changes nothing but files, so a call that changed none of them keeps the results.
- The extensions and the knowledge are passed as before.

| A host uses | For |
|-------------|-----|
| `AgentRunnerFactory.CreateForEngineering` | Creating the runner of one engineering task |
| `EngineeringTask`, `EngineeringTaskKind` | Describing the task: what to do, what kind of work it is, which target verifies it, and under which identifier it is kept |
| `EngineeringOptions` | The checkpoint directory, the baseline run, the required pull request and the clock |
| `EngineeringTaskRunner` | Starting a task and continuing a task |
| `AgentOptions` | The iteration limit and the limit of the conversation |
| `FileTaskCheckpointStore`, `TaskCheckpoint` | Listing the tasks that can be continued, and reading the state and the pull request of a task |
| `ITaskCheckpointStore`, `IRunCheckpointer` | Keeping the checkpoints somewhere else, or saving the state of a run in another way |

## Design decisions

- **Evidence, not claims.** A model that says that it reproduced a bug, or that a refactoring kept the behavior, may be wrong. A failed test in the record of the task and a test count cannot be. The evidence gates extend the principle of M5, which accepts a build and a test run and not the word of the model.
- **The host names the kind.** A wrong guess would apply the wrong evidence: a bug fix that is taken for a feature would need no reproduction. The kind is cheap for a host to provide and expensive for the agent to get wrong.
- **A general task is unchanged.** The engineering parts add to a task that asks for them. A task without a kind runs as a coding task with the same instructions and the same criteria.
- **The runner establishes the baseline, not the model.** A baseline exists only before the first change. Leaving it to the model would make a single forgotten step fatal for the whole task.
- **A test is known by what the runner reports about it.** The name is not enough, and the identifier in the result file is not enough either: a runner can give one to several rows, and it can change with the place of the workspace. So the assembly, the method, the name and the identifier of a case count together. Where they do not tell two tests apart the agent has to reproduce the bug again. A run that is repeated costs less than a fix that was none.
- **The order of the runs makes the proof.** That a test failed and that it passes are two facts, and they show a fix only in this order and with a change between them. The task keeps its runs in their order, and with every change what identifies the content of the file before and after it, so neither a time nor a new part of a checkpoint had to be recorded. A filtered run still takes no result back, because it is a tool of the search and verifies nothing. What its failure means is a question for the evidence of a fix, so a task of another kind is completed as before.
- **A repeated run is no fix.** An agent that is told that its success is older than the failure could run every test once more and be done, and a test that fails alone and passes among the others would count as fixed. So a change has to come between the two. Writing the same content again would be the same way around this, and so would a change that is taken back.
- **The content of the files says what changed.** A tool that succeeds did what it was asked for, and that can be what the file contained already. A tool that fails can have written a part of it. So the files are compared before and after a call, and the whole content counts: the time of a file changes also when its content does not, and its length can stay when its content changes. A content that cannot be read counts as changed, because a result that is established again costs less than one that describes other code.
- **Only equal runs are compared.** The number of tests of a solution and of one of its projects cannot be compared. Comparing the baseline with the latest run of the same target avoids both a false alarm and a missed loss.
- **Exact text instead of line numbers or patches.** Line numbers move with every edit, and a patch that does not apply is hard for a model to repair. A text that must occur exactly once either changes the intended place or fails with a reason.
- **A checkpoint keeps the task, not the conversation.** A conversation grows with every tool result and cannot be continued in a new context window. What matters about a task is its plan, its notes and its evidence, and these are small. The model is made to write down what matters, which also survives the shortening of a long conversation.
- **No rollback.** The workspace belongs to the user and to Git. A checkpoint that restored files could destroy work that was done between two runs.
- **Shortening instead of summarizing.** A summary needs a model call and can invent or lose facts. Shortening is predictable, and the tools can bring back what was removed.
- **The pull request reports what was verified.** Its description is built from the record of the task, so it cannot say that the tests pass when they do not. Opening a pull request needs credentials and a decision of the user, so it stays with the host.
- **Versions are edited in place.** The package tool does not run a package command: it needs no network, works with central versions, keeps the form of the file, and changes the version in every file that defines it in one approved step.
- **A property is followed by reading, not by evaluating.** MSBuild can say which value a property has in a project, and not in which place of which file this value is written. So the tool finds the places itself, and it changes a version only when every place that can set it shows a plain value. What it cannot see through it leaves alone, and it says so.
- **References come from the syntax.** As the symbol index of M10, the search works on code that does not build, which is the state of the code in the middle of a refactoring.

## Limitations

- The kind of a task is not derived from its description. A host that does not know it starts a general task.
- References are found by name. Names are not resolved, so two symbols with the same name are both listed, and only C# is searched.
- Untested code is known only after a passing run of every test, and at the level of lines. Conditions are judged by what one report says about a line.
- The package tools know nothing about the versions that exist, about vulnerabilities and about lock files. A property that holds a version is followed by reading the files. Conditions and imports are not evaluated, so every place that sets the property is changed, also one that no project uses. A version that is put together from a property and other text is not changed.
- An upgrade that was taken back is noticed by the content of the files that define the versions. It is not noticed when another change remains in one of these files, and the pull request names it then as well.
- A baseline needs a target whose tests pass. Tests that fail at random can stop a task before it starts, or block its completion.
- A lost test is noticed by the number of tests, not by their names. A test that is replaced by another one is not noticed.
- A reproduction is a test that failed. The agent cannot know that it failed because of the bug: a test that failed because the task itself had broken the code for a while looks the same. A reproducing test that is renamed is no longer recognized. Its content is not compared: whether a test that was changed still tests the bug is a question for the review.
- The evidence shows that the content of a file is another one than at the failure, and not that this is the fix. Whether the change belongs to the cause in the notes is a question for the review. What a command changed in files that Git ignores, and what somebody changed without the tools while the task worked, is no change of the task, so a fix that consists of it alone is not recognized. After a task was continued the content at a failure of the earlier run is not known any more, so it counts as another one.
- Only the evidence of a fix looks at a filtered run that fails after every test had passed. It does not stop a task of another kind, whose pull request names what failed. When the tests of one project fail and those of another one pass with the same code, the later run decides for every kind of task, and the pull request names what failed in the other one.
- A case of a theory is known as far as the test framework tells the cases apart. After the workspace was moved or is opened by another path, after its output directory changed, and after the test class got another collection, xUnit v3 reports the rows of a theory as other cases, so a bug that a row reproduced has to be reproduced again. On Linux and macOS the same holds between a run with a target and one without, when the workspace is opened through a link. A row that is found while the theory runs is known by its name alone, and not at all when the name is cut off.
- A checkpoint does not contain the files and does not roll them back. Changes between two runs are not detected; the new run is told to look at the files first.
- The checkpoints are not safe for concurrent use. One process works on a task at a time.
- The conversation is limited by characters, not by tokens, and the shortening removes text without summarizing it.
- A pull request is described, not opened. Nothing is pushed.
- A migration has a workflow and a plan, but no knowledge of a specific framework or library.
- Behavior with a real model provider is not validated. All tests use a scripted model.
