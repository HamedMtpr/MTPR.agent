# M11 — Autonomous Software Engineering: Testing

- [Back to index](index.md)

## Scope

The scenarios below describe what the tests of the engineering agent establish. They are written at four levels:

- **Rule scenarios** check one rule on a state of a task, a report, a project file or a conversation that the test supplies, with a clock that the test sets. Rules that read or change files run on a temporary directory.
- **Integration scenarios** run a tool on a real Git repository, or call the tools through the tool registry of a coding task.
- **Composition scenarios** run the engineering agent as it is assembled in production. The model and the commands are scripted.
- **End-to-end scenarios** run the engineering agent as it is assembled in production on a real project, with the real compiler, the real test runner and real Git. Only the model is scripted.

How to run the tests and measure coverage is described in the [testing index](index.md).

## Editing files

- A text that occurs once is replaced, and the result says how many edits were applied.
- Several edits of one call are applied in their order, each to the result of the edit before.
- A text that occurs several times is rejected with the number of its occurrences, and replaced everywhere when the edit asks for it.
- When a later edit does not match, no edit is applied and the file is unchanged.
- An empty text to replace, a call without edits and a file that does not exist are rejected.
- A file with Windows line endings is matched and written with its own line endings, whichever line endings the edit uses.
- A byte order mark is kept. A file that is not UTF-8 text is rejected and left as it is.
- A denied edit changes nothing, and a path outside the workspace is rejected.
- Edits that leave the text as it is ask nobody and write nothing, and the result says that nothing changed. This holds for a text that is replaced with itself, with either kind of line endings, and for an edit that a later one of the same call takes back. Writing a file again with the text that it has does the same, with and without a byte order mark, and also when the model writes line feeds for the Windows line endings of the file. Writing an empty text creates a file that does not exist yet.
- A file that is replaced keeps its byte order mark and its line endings. The user sees only the lines that the model wrote anew, a file with both kinds of line endings gets the one that most of its lines have, and Windows line endings that the model asks for are written.
- A directory is neither edited nor written, and nobody is asked about it.

## Moving and deleting files

- An approved move creates the missing directory and moves the file. A denied move keeps it.
- A source that does not exist is rejected. An existing file or directory at the destination is never overwritten.
- An approved deletion removes the file. A denied deletion keeps it.
- A file that does not exist is reported. A directory is neither moved nor deleted, and nobody is asked about it.
- Paths outside the workspace are rejected.

## Test runs as evidence

- The result files of a test run give the names of the passed and of the failed tests. The files of several test projects are joined, a result without a name is skipped, and a file that cannot be read does not hide the others.
- A directory without readable result files, and a directory that does not exist, give no names.
- The result files are deleted when they are read, also those of a filtered run and of a run that is stopped. One that a program still holds open stays and changes nothing in the outcome.
- A run before the first change is kept as a baseline. A run after a change is not one.
- Without result files the failed tests are taken from the output. With result files a test is named as the test framework names it, with the arguments of a theory.
- The passed tests are those of the latest run.
- Every name of a failed test is kept once, and at most two hundred of them. Of failed tests that share a name each one is kept as a test of its own, and at most two hundred of them as well.
- A filter is passed to the test command and shown to the user who approves the run.
- A filtered run is kept as evidence and changes neither the test result nor the number of tests of the task. A filtered run that passes does not verify a change.
- A test that fails in a filtered run after the run of every test still counts among the tests that passed in that run. It is not fixed, and it is known as a later failure.
- A filter that matches no test fails the run.
- A filtered run collects the names of its tests and no coverage. A blank filter runs every test.
- A filter in which the command line of .NET would read more than a filter is refused before the user is asked, and nothing is started. The other characters of a filter are passed on as they are.
- The task keeps every run in its order, and it knows which runs of every test happened since the last change. A later test run replaces the verification result but not those runs; a change empties them.
- It also knows whether the code has changed since a run, filtered runs too. The content of the files decides, and not the number of changes: a file that got its old content back is the file of that run, after one change and after several. A command that changed nothing is no change, and a content that is not known counts as another one. The files whose content is another one than before the task are named once each.
- A prepared pull request is discarded by a filtered run in which a test fails. It stays after a filtered run that passes, and after one that names no failed test.

### Which test a result belongs to

- Tests with one displayed name are kept apart: rows of a theory whose arguments are cut off, methods with one display name, methods of two classes, and tests of two projects and of two target frameworks.
- A method that is the test is known by its assembly and its method. Its identifier does not count, so it is the same test after the workspace was moved. A row that the framework knew before the run is known by its identifier as well.
- Rows that were found while the theory ran have the identifier of the method and are told apart by their names. One whose name is cut off, with the marks of xUnit, with dots or with an ellipsis, has no identity, and neither has a test of NUnit whose arguments are cut off.
- Results that share everything that is known about them have no identity, whatever the outcome of each is, also when they stand in two files.
- A result without a definition, a definition that leaves something open, and the result that sums up the rows of a method have no identity. Their names are read all the same.
- The assembly is named relative to the workspace and as the file system keeps it, also when the runner reports the place behind the link by which the workspace was opened.
- **The identity outlives a build and a wider run.** Seven tests of a real project fail that show five names only. The code is corrected and built again, and the project and then the whole solution are tested. Each of the seven is found again among the tests that pass, and the eighth test, which has the name of one of them, is none of them.

## History and branches

- The log and the diff accept a revision and a range, with and without paths.
- A commit is shown as a summary without paths and in full for the given paths.
- The blame takes one path, with a range of lines and a revision when they are given.
- The current branch and the summary ignore paths.
- These operations run without approval.
- A revision that could be read as an option, a show without a revision, a blame without exactly one path and a malformed range of lines are rejected before Git runs.
- A branch is created after approval and switched to. A denied creation runs nothing, and a missing or unsafe branch name is rejected.
- Reading the history and creating a branch keep the build and test results of the task. Every other Git operation discards them.

## References

- The use of a name is told from its syntax: a declaration, a call, a creation, a use as a type, or another use. This holds for the name of a type and for the name of a member.
- A generic name is found like a plain name, and the left side of a qualified name is a use.
- Every place names the member or the type that contains it, also in nested namespaces and nested types. A declaration is contained in what encloses it.
- Only the identifier itself is found: not a longer name, not a comment and not a string. An identifier with a verbatim prefix is the same name.
- A reference in a documentation comment is found in the member that it documents.
- A file with syntax errors is read as far as it can be parsed.
- The C# files of the workspace are searched; other files and build output are not. A file that does not contain the name is not parsed.
- The search follows a file that was changed or added.
- Files beyond the file limit, files over the size limit and files that cannot be read are counted.
- The tool lists declarations first and production code before test code, shows every place with its role, its container and its source line, and narrows the result to a path.
- The name is trimmed. A name with a namespace, with arguments or with spaces is rejected before anything is searched.
- When there are too many places, the first ones are shown and the rest is counted. The result says when files were not searched and when nothing was found. A path outside the workspace is rejected.

## Untested code

- The lines that no test executed are listed as ranges, with the number of executable lines of the file.
- Lines that cannot be executed do not split a range.
- An executed line with a condition of which not every outcome was taken is listed separately.
- The least tested files come first, and a file without a gap is left out.
- A line counts as executed when any type or any report executed it, and what one report established is kept when a later report knows less.
- A file is found below a source directory of the report, by its full path, and below the workspace root.
- A file outside the workspace, a file that no longer exists, a path that is not rooted in the workspace and an entry without a file name are left out.
- A file that two reports name in two cases is one file where the file system finds it by both names. Two files whose names differ only in case have their own gaps.
- A line without a usable number is skipped, and a line without usable hits counts as not executed.
- A report that names the physical location of a workspace that is reached through a link is resolved to the workspace.
- The links of a path are resolved one after the other, also the links in the target of a link, and the parts of a path that do not exist are kept.
- No reports give no gaps. A report that is not XML is an error.
- The tool shows the gaps of every file, narrows them to a path, and leaves out test code. The path is accepted with `./` before it, with a separator at its end, and in another case where the file system finds the directory by it.
- With too many files, and with too many ranges in one file, the first ones are shown and the rest is counted.
- The tool says when every line was executed.
- It fails when no test run measured the current code: before any run, after a run that left no report, and after a change. A report that cannot be read fails with the reason. A path outside the workspace is rejected.

## Packages

- Project files and the MSBuild files that projects import are recognized as files that can reference packages.
- The packages of a project are listed in the order of the file: a version as an attribute, as an override, as a child element and as a range, a reference without a version, a reference that updates another one, and a version that is the value of a property.
- Central versions and global references are listed with the kind of their entry. A project with an XML namespace is read.
- A reference without a name, an item that removes a reference, other items and commented references are left out. A text that is not XML is an error.
- Changing a version changes only the version: for every way of writing it, with both kinds of quotes, with spaces around the equals sign, with attributes in any order, and with an empty version.
- The place of a version is found with every kind of line ending, with attributes on lines of their own, and behind characters outside of the basic plane.
- A version that is not plain text, because it contains a comment, a character data section or a condition, cannot be changed in place.
- The properties that a file sets are listed in the order of the file with their values, without those that a target sets. Changing a property changes only its value, also behind a condition and when the property has the name of an item, such as `PackageVersion`. A value that is not plain text cannot be changed in place.
- The list shows every package with its versions and the files that define them, the projects that reference it without a version, and versions that are properties as they are written. Build output is not read.
- The list is narrowed to a path, however the path of the directory is written. Files that cannot be read are named: a file that is not XML, not UTF-8 text, too large or missing.
- With too many packages the first ones are shown and the rest is counted. The list says when nothing was found, stops when it is cancelled, and rejects a path outside the workspace.
- An approved update changes the version, keeps the line endings and the byte order mark of the file, and records the upgrade.
- Every place that defines the version is changed, in every file, whatever the case of the package name; each earlier version is recorded.
- A path limits the update to the files below it, however the path is written. In another case it reaches the directory only where the file system finds it, and no other file is changed.
- A version that is the value of a property is changed where the property is set, at every place that sets it and whatever the case of its name. A place that clears the property is left alone, and so is what another project sets.
- Every package that takes its version from this property is named in the question to the user and in the result, and its upgrade is recorded. Places that hold the version themselves are changed in the same step.
- A path reaches a property through the file that sets it. When the path leaves this file out, the update fails, names the file and asks to repeat the call without the path.
- A version that only contains a property is left alone and reported, and so is one whose property no file sets or takes from another property. When only such versions exist, the update fails, names the property and says how to change the version and still record the upgrade.
- A denied update changes nothing and records nothing.
- A name that is no package identifier and a version that is no version are rejected. Versions with a suffix, ranges and floating versions are accepted.
- The update fails when no file defines a version of the package, and it names the files below the path that could not be read. It fails when the package already has the version, also when a property holds it.
- When one place cannot be changed in place, no file is changed.

## Engineering tasks

- A task without a kind is a general task for the whole workspace with a new identifier. Given values are kept, and the target is trimmed.
- A missing description, a missing target, an unknown kind and an invalid identifier are rejected.
- An identifier consists of letters, digits, hyphens and underscores. What cannot name a file is rejected.
- Every kind but the general one has a workflow that names its steps, its tools and the evidence of its completion, and that ends with the rule for tools that are not available.
- Every kind has a name of its own as it is written in a sentence.

## Evidence of a kind

- A general task needs nothing.
- A feature needs a plan. The unfinished steps are named, the first ones by name and the rest by number, and a plan whose steps are done is accepted.
- A refactoring, a migration, a dependency upgrade and test generation need a baseline. Neither a filtered run nor a run after a change is one, and the first run of every test before the first change is.
- A baseline that failed is rejected.
- The tests of the baseline have to run again after the last change. A filtered run and a run of another target do not count.
- The baseline is compared with the latest run of the same tests, also when a run of another target follows, and however the target is written: with `./`, a doubled separator, backslashes, `a/../b` and as a full path, for the baseline and for the later run, and also when no file has the path.
- Another case of the target is the same target exactly where the file system finds the project by it. Where it keeps two projects apart, the tests of the other one are rejected, although they are more and all of them pass. Without a known workspace another case is another target.
- An empty target and the only solution of the workspace are two targets. A filtered run does not count, however its target is written.
- Tests that passed before the first change and fail now are rejected.
- A refactoring is rejected with fewer tests than the baseline and accepted with as many or more. Test generation is rejected unless it has more, also before the first change.
- A migration without a plan and without a baseline needs both.
- A dependency upgrade needs a recorded upgrade that is still there. It is rejected when the files that define the versions have their old content again. It is accepted when nobody knows what they contain now, and when the version stands in a property.
- A bug fix and a regression fix need a test that failed during the task, and a recorded cause.
- After the reproduction nothing more is asked until the tests pass. The fix is accepted when a test that failed passes in the latest run, and rejected when none of them does or when the run does not name its tests.
- The fix is rejected when another test of the same name passes: another row of the theory, a test of another assembly, and what is left after the reproducing row was removed. The reason names the test and says how the bug is reproduced again. When the row that failed passes as well, the fix is accepted.
- A bug that was reproduced by a filtered run is fixed when the same test passes in a run of every test, and not when it passes in another filtered run.
- Failed tests of which nothing but the name is known do not count as fixed, whatever passes later.
- A blank note is not a recorded cause.
- The evidence is added to the criteria of every coding task, and a general task is unchanged.
- When the host requires a pull request, it is needed as the last criterion, it is met once the pull request is prepared, and it is needed again after a change.

### The order of the runs

A fix has one order: a test fails, the task changes the content of a file, and the same test passes in a run of every test that no failure follows. These scenarios hold for a bug fix and for a regression fix.

- **The success came first.** Every test passes, and a test fails in a filtered run afterwards. The test is not fixed, and completion is rejected although the build, the tests and the review passed. The reason names the test and asks to run every test again.
- **The test fails again.** A test that was fixed fails once more in a filtered run. It is not fixed any more, until every test passed after another change.
- **A filtered run that passes** after the failure is not enough, and every test has to run. After a fix that was accepted it takes nothing back, and neither does a filter that matches no test.
- **Two tests with one name** have an order each. When one of them fails again, the other one stays fixed. When the later run knows its failure by the name alone, neither of them is fixed, and a test of another name is not in doubt.
- **Another test fails** after the run of every test. The fix is rejected, and accepted when every test passed once more, without a change for the other test.
- **Nothing changed between the failure and the success.** The fix is rejected although the order is right, also when a command that changed nothing ran in between, and also when a change before the failure did not end it. The reason names the tests.
- **A call that succeeds and changes nothing** is no change either. The fix is rejected when a text was replaced with itself, and when a file was written again with the content that it has.
- **A change that was taken back** leaves the code of the failure. The fix is rejected, whether the tests ran between the two changes or not, and also when a command put the old content back or a file only moved away and back. It is rejected as well when the test had failed with the change too, because its first failure belongs to the code that is there in the end.
- **The fix came first.** It is accepted when it was taken out, the test failed, and every test passed after it was put back. When the test had failed with the fix before, every test has to pass with it before it is taken out. A filtered run, a run of another target, a run that failed and a run with another change do not stand for this run.
- **Many failures** are named up to a limit, and the rest is counted.
- **The failures that came later** are named once each, in the order in which they were seen. There are none when no run of every test is known, when that run failed itself, and when the code has changed since.
- **What failed in another run with the same code** is named when the latest run of every test passed, such as a test of another project. It is left out when the same tests ran again, when the latest run shows that the test passes, and when the code has changed since. A run of every test that failed without naming a test is named by its target.
- **A required pull request** is needed again together with the proof, when a test fails after the description was prepared.

## Changes that the target verifies

- A deleted source file is accepted when the target is the project that owned it, or when the target still compiles other sources of that project. It is rejected when the target compiles only sources of other projects, of a project in a folder below, or nothing at all.
- A deleted source file without an owning project is judged by its folder.
- A file that projects inherit is accepted when a project of the target lies in or below its folder, whatever the case of its name. Another shared file is not.
- A file of a referenced project is accepted when the target compiles that project, and rejected when it does not or when no source was evaluated.
- The build and the tests may write their target in two ways, and the project and its changed sources are found by all of them. In another case they are found exactly where the file system finds the file, and on Windows a short name finds them as well.
- Of two projects whose paths differ only in case, a build of the one does not match the tests of the other, and it does not cover the sources of the other.
- A source that comes from outside the workspace or from another drive belongs to no project of the workspace, and a changed path that no file can have is named as uncovered.
- A changed file that several calls wrote in different ways is named once.
- The build tool and the test tool pass the same project to the command that the session keeps. A target with backslashes is found on every system, one that leads out of the workspace is refused before anything runs, and a target that finds no file keeps the case in which it is written. The target is found before the command runs, so a project that the command removes keeps its name in the record.

## Commands that the tools run

- A command finds every switch that loads a profiler turned off: for .NET, for .NET Framework and for notification profilers.

## Progress notes

- Recording replaces the notes of the task and keeps its build and test results.
- Missing text and text that is too long are rejected and keep the earlier notes. The longest allowed notes are accepted.

## Pull request

- The description contains the summary, the task with its kind, the branch, the commits, the changed files with what happened to them, the size of the change, the plan, the results of the build and the tests, the baseline, the tests that failed and pass now, the package upgrades, the result of the review, the notes and a warning about uncommitted work.
- What a task does not have is left out, down to a description of a task that only has changes.
- A failed build and failed tests are reported as such. A baseline that failed is not reported as a baseline.
- A review is reported as missing, as incomplete with the number of its reasons, with its blocking issues, with its other findings, or as clean.
- A test is reported as one that failed and passes now only when it is the same test. Another test of its name is not reported, and several fixed tests that share a name are listed once with their number.
- A test that failed after every test had passed is named with this, directly below the result of the tests. It is not reported as one that passes now.
- A test that failed and passed with the same code is reported as such, on a line of its own, and not as one that passes now.
- An upgrade that was taken back is not named.
- What failed in another run with the same code follows: the names of the tests, or the project whose tests failed without a name.
- Long lists of files and tests are shortened, and so is a long task description.
- The tool reads the branch, the commits, the changed and the untracked files, the size of the change and the uncommitted files from Git, in this order, with settings that keep paths readable and warnings out of the output.
- Renamed, copied, deleted, added and modified files are told apart, and a line that is no change is ignored.
- The title is put on one line and the summary is trimmed.
- The prepared pull request is kept with the task and returned to the model.
- The tool fails when a Git command fails, whichever one it is, and prepares nothing then.
- It rejects a blank or too long title and summary, a task that changed nothing, changes that are not built or not tested, and a task whose commit from before the first change is not known.

## Long conversations

- A message is replaced by a new text and keeps its role. A position without a message and a blank text are rejected.
- A conversation within its limit is not changed.
- The oldest long messages are shortened until the conversation is within its limit, and no further.
- The task and the latest messages stay as they are, however long they are.
- A shortened message keeps its role. A short message is left, because shortening it saves nothing.
- The instructions count towards the limit.
- A message is not shortened twice, and a character pair is never split.
- The options keep the limit of the conversation, have none by default, and reject a limit that is not positive.
- The agent loop shortens earlier messages before a model call that would exceed the limit and logs it. Without a limit, and within it, every message is kept.

## Checkpoints

- A task without a checkpoint is not found, and looking for it creates nothing.
- Saving creates the file and its directory and keeps every property, also for a store that is created later. What is derived from other properties is not written.
- A task that is in progress is kept without an outcome, without a commit and without a pull request.
- Saving replaces the earlier checkpoint of the task and leaves no temporary file.
- The checkpoints are listed with the latest saved first. A missing directory gives an empty list, and files that are no checkpoints are left out, including a copy of a checkpoint under another name.
- A file that cannot be understood is rejected with the reason: text that is not JSON, another version, missing parts, a file that names another task, an unknown kind, a kind that is written as a number, lists with missing entries, and a failed test of which a part is missing.
- A test run that only names its failed tests, as earlier versions wrote it, is read, and no test is made up for a name.
- The smallest complete checkpoint is read.
- An identifier that is not valid is rejected on reading and on saving, so that it cannot lead out of the directory. A blank directory is rejected.
- The options keep the checkpoint directory as an absolute path, run the baseline and require no pull request by default, keep other settings, and reject a blank directory.

## Starting and continuing a task

- Starting saves the first checkpoint and sets the kind of the task. An identifier that is in use is rejected and its checkpoint is left alone.
- While a run is in progress, the state of the task is saved without an outcome: the plan, the notes, every changed path once, the commit, the test runs, the upgrades and the pull request. At the end the outcome is saved.
- Saving before a task was started or restored is an error.
- Continuing restores the state, returns the task as it was started, and marks the task as in progress again. The pull request and the verification of the earlier run are not restored.
- A checkpoint that holds the target of the baseline in another way of writing keeps it, and the baseline is recognized after the continuation, also when the root of the workspace does not exist.
- The reproducing test keeps its identity through the checkpoint: after the continuation its success counts as the fix, and the success of another test of its name does not. A checkpoint that has the names alone asks to reproduce the bug again, and the fix is accepted after that.
- The order of the runs outlives the checkpoint. A test that failed after the run of every test is not fixed after the continuation, because no success of the earlier run comes back. A new run of every test shows that it is fixed, also when the change was made between the two runs of the task, where nobody saw it. When the test fails once more in the new run, a change has to follow.
- The iterations of the new run are added to those of the earlier runs, and the runs are counted.
- An earlier run without an outcome is described as interrupted.
- A task without a checkpoint and a task that is complete cannot be continued, and nothing is restored then.
- The runner starts the task, logs it and runs the agent loop. A kind without a baseline runs no tests before the loop.
- For a kind with a baseline the tests run before the loop, on the whole workspace or on the target of the task, and the number of passed tests is logged.
- When the tests fail or the run is denied, the loop is not started. The task ends as failed with an explanation and the output, which is shortened when it is long, and the outcome is saved.
- A cancelled baseline ends the task as cancelled and saves its state. A cancellation that does not come from the run is passed on.
- A checkpoint that cannot be saved then is logged and does not change the outcome.
- A host that turned the baseline off gets no test run before the loop.
- An identifier that is in use is rejected, and the same runner can then start the task under another identifier.
- Continuing restores the task and runs the loop. A task with a baseline runs none again, a task with changes and without a baseline cannot get one, and a task that stopped before its baseline gets it now.
- A runner that worked on a task accepts no second task and no continuation.

## Instructions of an engineering task

- The instructions name the kind and give its workflow.
- A general task without anything of its own gets no context, and so does a task of another type.
- The target is named with the advice to pass it to the build and test tools.
- A required pull request is announced.
- The baseline is reported with its number of tests and its target, or with the whole workspace. A baseline that failed is reported as missing. Nothing is reported for a kind without a baseline and for a run after the first change.
- A continued task is told how the earlier run ended and what it left: the plan with the state of every step, the notes, the changed files once each, the tests that failed, and the changed package versions.
- What the earlier run did not leave is said as well.
- Long lists and a long outcome are shortened.

## Agent integration

- The tools that change files are registered in their order, in the general and in the coding registry.
- The engineering tools follow the coding tools.
- In the coding registry every tool that changes files is wrapped by the change tracking, including the package tool. The tools that only read or record are not.
- A moved file is recorded with both of its paths.
- A changed file is recorded by one path, whatever the calls write, and also when the call deletes it. Without a known workspace, and when no file can have the path, it is recorded as it is written.
- An updated package is recorded with the files that changed and with the upgrade. The path of the call does not count as a changed file.
- Recording progress keeps the build result. So do a move and an upgrade that changed no file, and a command discards it also then.
- The agent loop saves the state after every iteration and at the end, and logs the save of the finished run once, before the outcome is remembered.
- A run that reached its limit and a cancelled run are saved, the latter with a token that is not cancelled.
- A state that cannot be saved is logged for every attempt, and the run keeps working and keeps its outcome.
- Without a checkpointer nothing is saved.

## Composition scenarios

- **The parts of the instructions are in their order.** The engineering tools follow the coding tools and precede the tools of the knowledge and of the extensions. The workflow of the kind follows the coding workflow and precedes the knowledge and the context of the extensions.
- **A general task has the instructions of a coding task.** Both agents send the same first request.
- **A bug fix cannot be declared complete before the bug was reproduced.** The final answer is answered with the missing build, the missing reproduction and the missing cause.
- **A required pull request is announced and enforced.** It is the last line of the instructions and the last unmet criterion.
- **The baseline runs through the test tool.** The user approves it like every test run, the command names the target, the run starts with its result, and the checkpoint holds the run.
- **Failing tests stop the task before the model is called.** The outcome names the failed test, and the checkpoint keeps the outcome and the run.
- **A task is continued by a runner that only has the checkpoint.** The first run records a plan and notes and reaches its limit. The second run gets the original task and a briefing with the outcome, the plan and the notes, and the checkpoint counts both runs and their iterations.
- **The state is saved while the task runs.** Every iteration finds the state of the iterations before it.
- **A checkpoint directory inside the workspace is rejected**, and so are missing options and a missing workspace root.

## Integration scenarios

- **The history names the commit that changed a line.** In a real repository with two commits, the log of a file lists both, the blame of a line names the second commit and the blame of the earlier revision does not, and a commit is summarized without paths and shown in full for a path.
- **A branch is created for a task.** The new branch is the current one, creating it again fails, and the build and test results of the task are kept.

## End-to-end scenarios

**A bug is reproduced, the task is continued after the iteration limit, and a pull request is prepared.**

- The workspace is a real Git repository with a library that subtracts a discount twice, and its tests. The checkpoint directory lies outside it, and the host requires a pull request.
- The first run adds a test for the wrong total and runs only that test, which fails. It tries to complete and is told that the tests have to pass and that the cause is not recorded. The reproduction is not asked for any more.
- It records the cause and a plan, and it reaches its iteration limit. The checkpoint holds the outcome, the notes, the changed test file, the commit from before the change and the failed test with its name and its identity.
- A new runner continues the task. Its instructions contain the workflow of a bug fix and what the first run left. It looks at the state of the repository, fixes the cause with an edit of one line, creates a branch and commits.
- After a real build, a real run of every test and a review by the independent reviewer, the only missing criterion is the pull request: the test that failed in the first run passes now.
- The pull request is prepared and the task completes. The checkpoint holds the description with the task, the branch, the commit, the changed files, the finished plan, the results, the test that failed and passes now, and the cause. It has no warning about uncommitted work.
- A complete task cannot be continued.

**Another test of the same name does not stand for the reproduction.**

- The workspace is a real Git repository with a method that writes a title as a part of an address, and a theory with one title that tests it. Two spaces between two words give two hyphens instead of one.
- The model reproduces the bug with a second title in the theory. The two titles differ behind their fiftieth character, so the real test runner shows both with one name. One of them passes, and the other one fails.
- The model records a cause, changes the code without fixing it, and takes the second title out again. The real build, the remaining test and the review pass.
- Completion is rejected for one reason: a test of the same name passes, but nothing shows that it is the one that failed. The reason names the test.
- The model puts the title back and fixes the bug. After a real build, a real run of every test and a review, the same case passes that failed before, and the task completes.
- The checkpoint holds the three runs with their number of tests. The failed test has its assembly, its method, its name and the identifier that tells it from the case with the same name.

**A success from before the failure does not stand for the fix.**

- The workspace is a real Git repository with a class that knows what the shipping of an order costs. Its usual price is described and not set, so the shipping costs nothing until somebody sets a price. The tests of the project run in the order of their names, so no result depends on chance.
- The model adds a test for the usual price and runs every test. The new test passes, because the test before it has set a price. Then the model runs the new test alone, and it fails.
- The model records the cause, and the review finds nothing. Completion is rejected for one reason, although the build and the run of every test passed: a later run with a filter failed. The reason names the test.
- The model runs every test once more without a change, and all of them pass. Completion is rejected again for one reason: nothing changed between the failure and the success.
- The model sets the usual price in the code. After a real build, a real run of every test and a review the task completes.
- The checkpoint holds the four runs in their order, and the failed test of the second one with its identity.

**Writing the same content again does not stand for the fix.**

- The workspace is that of the scenario before: the shipping costs nothing until somebody sets a price, and the new test passes among the others and fails when it runs alone.
- After that failure the model replaces a statement of the code with itself. The call succeeds, and its result says that nothing changed. The real build, the real run of every test and the review pass.
- Completion is rejected for one reason: nothing changed between the failure and the success. The reason names the test.
- The model sets the usual price in the code. After a real build, a real run of every test and a review the task completes.
- The checkpoint holds the four runs with the number of changes before each of them. The statement that was replaced with itself is no change.

**A refactoring starts from the tests that pass and cannot lose one of them.**

- The workspace is a real Git repository with a type that two files use, and tests that leave one of its methods untested. The host passes the knowledge of the workspace.
- The tests run before the model is asked anything, and the run starts with their number.
- The coverage of that run shows the untested method by its lines, the packages of the test project are listed, and every use of the type is found before it is renamed.
- The model moves the file, renames the type in three files with exact edits, and loses a test on the way. The build and the remaining test pass.
- Completion is rejected, because fewer tests ran than before the first change. The model restores the test.
- After a real build, a real test run and a review, no use of the old name is left and the task completes, although the old file no longer exists.
- The checkpoint holds the four changed paths and the three runs of every test.

**The tests of another project do not stand for the baseline.**

- The workspace is a real Git repository with two test projects, `tests/App.Tests.csproj` and `TESTS/App.Tests.csproj`, that test the same code. The scenario needs a file system that keeps both. On Windows the test turns this on for its own directory, and it is skipped where the drive cannot do it.
- The task is a refactoring whose target is the first project, and its two tests pass before the first change.
- The model changes the code, and builds and tests only the second project. Its three tests pass, and the review finds nothing.
- Completion is rejected for one reason: the tests of the baseline did not run since the last change.
- The model builds and tests the first project and reviews again, and the task completes. The checkpoint holds the three runs with the path of each project.

## Coverage

- Line coverage: 100%
- Branch coverage: 100%

The coverage gate in CI fails below these values.
