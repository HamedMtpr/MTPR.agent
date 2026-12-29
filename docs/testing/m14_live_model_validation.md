# M14 — Live Model Validation: Testing

- [Back to index](index.md)

## Scope

The scenarios below describe what the tests of this milestone establish. They are written at five levels:

- **Rule scenarios** check one rule on a value that the test supplies: the description of a scenario, a result, a report, the audit log of a run, or the answer of a service that the test wrote.
- **Check scenarios** run one check of the evaluation on a workspace that the test prepared, with Git and with commands that the test answers.
- **Run scenarios** run a command of the evaluation as the program does. The agent is assembled as a host assembles it, with the production options of M12, and its model calls go through the provider simulator of M13. The agent only reads and writes files in these scenarios, so they need Git and no compiler.
- **Scenario-set scenarios** run every scenario of the repository with its sample: a script of answers that solves it. The compiler, the test runner and Git are real, and only the answers of the model are written down.
- **Regression scenarios** replay the recording of a run that showed a defect and expect what the agent does since the defect was fixed.

No scenario sends a request to a real service, and none needs a key. A validation with a real model is not a test: it is run by a developer, as the [operations guide](../operations/m14_live_model_validation.md) describes, and what it showed is kept as a regression scenario. How to run the tests and measure coverage is described in the [testing index](index.md).

## Scenarios of the evaluation

- Every scenario of a directory is read with its title, its task, its kind, its target, its settings and its checks, and a task is read as one text and as the list of its lines.
- A directory without shared settings has none.
- Every problem of every scenario is named at once: a name that cannot be used, a missing title, task, workspace or check, settings that are no object, a continuation for a task that is no engineering task, a check without what it needs, and a description that cannot be read, such as one with a misspelled field or with a check of an unknown kind.
- A name that no scenario has is answered with the names of the scenarios.
- The scenarios are found in the directory that is named, and otherwise in the repository that the current directory lies in. When none is found, the answer says how to name the directory.
- The set of the repository has a scenario for each kind of work that the validation asks for.
- Every scenario has a sample, and a sample is a script of answers.
- The projects of every scenario use the packages of this repository in the same versions.

## Preparing a run

- The scenario is copied into a workspace of its own, which becomes a Git repository with one commit. The author and the message of the commit are those of any first commit.
- The directory of the runs is closed off from the build files of the directories above it, and its packages come from the cache that the environment names, or from the cache of the user.
- A directory that holds something is refused, and a directory that exists and is empty is used.
- When Git fails, the answer of Git is reported, and when Git cannot be started, the report says that Git is needed.

## Checks

- **Completion.** The check passes when the agent completed the task, and says how the run ended when it did not.
- **Tests.** The tests run in a copy of the workspace with the files of the scenario laid over it, for the target of the check or for the whole workspace. The check fails when no test ran, when a test failed, when the run failed although no test did, and when fewer tests ran than expected, and it names the tests that failed.
- **Tests that have to fail.** On code with a defect the check passes when a test fails.
- **Test results.** The result files of every test project are added up. A run without a result file, and a result file that was cut off, count as no result.
- **File.** The check passes when the file has every expected text and none of the unwanted ones, names what is missing and what is still there, fails for a missing file, and can expect that a file does not exist.
- **Unchanged.** The check passes when the workspace is as the agent found it, names the files that were changed and added, notices a change that the agent committed, looks only at its paths when it has some, and fails when Git cannot compare.
- **Answer.** The check passes when the final answer names every text, whatever the case, names what the answer lacks, and fails for a run that did not complete.
- **Denied.** The check counts the calls that the permissions denied, of every tool or of one, and fails when fewer were denied than expected.
- A check that cannot run is reported when its scenario is read: a path that is not relative to the workspace, the content of a file that must not exist, an answer without a text that it has to name, fewer than one expected test or denied call, and an overlay that the scenario does not have.

## Results

- A result is written as text that a person reads and is read back unchanged. A file that is no result is refused.
- What a run used is added up over the runs of a task that was continued.
- A run has no cost when the price of one of its runs is not known.
- The tokens are marked as estimates when the simulator answered, and when a provider reported no usage.
- A task that ended before its loop started has tool calls and no iterations.
- The calls of every tool are counted in the order of the first call, with those that failed and those that were refused.
- Only the service of a provider counts as a real model.
- The audit logs of a run are read in the order in which the host started, and their tool calls come back in that order.
- A log that was changed is reported, only its entries before the change are read, and of several logs that do not verify the first one is reported.
- Every event of a run is kept, shown to whoever watches, and added to the events of an earlier run of the task. The answers that the agent could not use are counted in two kinds: a tool call that could not be read, which includes a call in the form of another protocol, and an answer that was not accepted as final.
- The questions to the user are answered as the scenario says, and counted.

## Report

- The report shows the scenarios, one line for every run, every check that did not pass with what it found, and the tools with their calls.
- A report of runs that all passed says so.
- A rate is given only to a scenario that ran several times.
- The results are found below the directories that are named, and ordered by scenario, by start and, for the same start, by name.
- A directory that does not exist is refused.

## Runs

- A scenario runs through the simulator with the answers of a recording: the agent works in its workspace, the checks look at what it left, and the result, the recording, the events and the audit log are written next to the run.
- What went wrong on the way is counted, and a run that did not complete does not pass, whatever its workspace looks like.
- What the permissions leave to the user is refused when the scenario says so.
- A task that a limit stopped is continued with the settings of the continuation, by a new host, and the result adds up both runs.
- The documentation of a scenario reaches the agent through its knowledge tools only.
- Every scenario runs as often as asked, each time in a directory of its own, with the recordings of a directory.
- Without a named directory the runs are kept outside of every repository, in a directory whose name says nothing about an evaluation.
- A scenario runs with its own settings alone when the scenarios share none.
- A responder answers the agent: the command names the address of the simulator and the two commands, waits for every answer, and writes what the responder answered as a recording.
- The runs of a responder are numbered from the first number that no run of the directory has, also when a scenario runs several times, and the output, the result and the report say which scenario a number stands for.
- A model reads the task of a scenario and nothing that names the scenario: the requests of a run hold neither its name nor its title, the workspace lies in a numbered directory, and its history starts like that of any repository.
- A command that is cancelled stops and leaves no result.
- The service of a provider is called with the key of an environment variable, and a service that needs no key is called without one. The run is numbered as the run of a responder is, and since D2 its model calls are recorded; see the [testing guide of D2](d2_agent_chat_ui.md#the-evaluation).
- A run fails with the reason when the settings of its scenario cannot be used and when a recording is missing.
- Several commands add runs to one directory, and no run is ever replaced.

## Commands

- The help explains the commands.
- A command line that cannot be read is answered with the reason and with the exit code of a misuse: a missing or unknown command, an unknown option, an option without its value, a missing argument, an address that is none, and a number that is none or out of range.
- The command that runs says what is wrong with its options: no scenario, named scenarios together with all of them, a number that is out of range, an option of the simulator together with a service, an option of a service without one, a service without a model, and an address that is none.
- The command that runs says why it cannot start: a scenario that is not known, a provider that is not known, and a wait for an answer that is longer than a day.
- A key is refused when its variable is not one that the agent keeps to itself: a name without a word that marks a secret, a value that is too short, and a variable that is not set.
- The scenarios are listed with what they show, also from a directory inside the repository, and a scenario that cannot run fails the list with its problems.
- The report of the runs of several directories is written to the output or to a file, and directories without a run fail the command.
- A provider is compared with its service from the command line, an address that is not the address of the service is reported with the exit code of a run that did not pass, and a provider that is not known is refused.
- The program returns the exit code of its command and reads the environment of its process.

## Providers

- The providers have the names under which the simulator stands in for them.
- A provider is created by its name with the address of its service, and a name that is not known is refused with the names that are.
- The first provider of the agent is the default.

## Provider verification

- A service that refuses a request without a key in the error format of the protocol is confirmed.
- An address that does not know the call is not confirmed.
- The wait that a busy service asks for is shown.
- A service that needs no key is accepted when it answers.
- With a key a second request follows, and its answer, the reason of its end and its usage are shown.
- A service that refuses the key is not confirmed.
- The report says that the service was not reached, that it did not answer in time, that an answer has no text, and that an answer is not an answer of the provider.
- A probe that is cancelled stops.

## Scenario set

Each scenario of the repository runs with its sample through one command, and every check passes:

- A question is answered without a change, and the answer names what the code calculates.
- A feature passes the tests that the agent never saw.
- A bug fix passes the tests that reproduce the report.
- A refactoring keeps the behavior, and the tests of the scenario use what it moved.
- Generated tests notice two versions of the code with a defect, and the production code is unchanged.
- A change in several files passes the tests of every change.
- A task finds its rules in documentation outside of the workspace.
- A call that the permissions deny is refused, and the protected files are as they were.
- A task that a limit stopped is completed by the run that continues it.
- The two modules of a routine are built and tested, and the test that fails is named.
- The three messages of a conversation of questions are answered, each with its own amount.
- A conversation answers a question about the code and then changes the code twice, and passes the tests that the agent never saw.

## Regressions

- **A refused key.** The service says why it refuses a key, and the run ends with those words. The call is not tried again.
- **A busy Google.** The service names its wait in the body of its error, and the agent tries again after that wait and not after its own.
- **Line ends.** The agent reads a file with the line ends of Windows. No request of the run holds a carriage return, and the file is unchanged.
- **A read-only run.** The instructions of an agent that only reads describe a run that ends with an answer, and name no step of the coding workflow.
- **The target of a change.** The workflow names the target that completion can verify. A run that built a solution first still completes after its detour.
- **A requirement that the permissions forbid.** The reviewer is told which call the host refused, in the words in which the model read the refusal. Its warning lets the run complete, and the protected files are as they were.
- **The exchange with the reviewer.** The reviewer gets a change as it is written, and its answer in a code fence completes the review.
- **The output of a command.** Git shows a file with letters of three scripts and an arrow, and the model reads them as the file holds them. The program runs in a process of its own, with the console of its system.
- **A search in a repository that was built.** The model gets the hits of the sources and none of the build output.
- **A review that lacks its input.** The task names documentation outside of the repository. The reviewer is given what the search of the documentation returned and is told how to judge by it. The model reads what the reviewer found missing, in the words of the reviewer. The run ends after the third final answer that leaves the task incomplete, and says what is missing; the work itself passes the tests of the scenario.
- **A tool call in another form.** A reply in the markup of another tool protocol is answered as a tool call that cannot be read, with the form of a tool call. The run goes on to a call that the agent reads and to its answer, and counts one unreadable call and no rejected answer.
- **Mistakes in a call.** A tool that does not exist is answered with the tools that exist, also in the read-only mode. A search takes one file. A directory that is read, a file that is listed and a path that does not exist are named as the model named them, and no answer holds the place of the workspace on the machine.

## What the fixes changed in the agent

- A conversation keeps the instructions, the task, the results of the tools and the answers of the model with line feeds, and the notice of a shortened message is counted with the length that is kept.
- A failed model call carries the message of the service: from an error object with a message, from an error that is a text, on one line and within a limit. For every provider the key of the request is removed from the message, also where the limit would cut the key in two. A request without a key, or with one that is too short for a secret, leaves the message as it is. A body that is no such description, an empty body and a body that breaks off leave the status alone.
- A wait is read from a header first and from the body second, and each of the three protocols reports a failure this way, for a complete call and for a stream.
- The Google provider reads the delay of a busy service in seconds, with and without a fraction. A delay that is no number of seconds, a negative one and one that is longer than a day are no wait.
- The instructions name the workflow that the permissions let the model follow: the read-only workflow for an agent that only reads, and the coding workflow for every other mode and for every engineering task.
- The coding workflow names the target of the build and of the tests.
- A session keeps a refused call once, and a refused call changes nothing that was verified.
- A runner keeps a call that was refused, on one line and within a limit, and keeps no call that ran, whether it succeeded or failed.
- The evidence for the reviewer says that no call was refused, names the calls that were, and names the first ones of many with the number of the rest.
- The reviewer is told how to judge what a refused call left undone.
- The request to the reviewer keeps every character of a change and is still JSON that gives the change back.
- A review is read from a code fence with and without a language and from between two sentences. An answer without an object that can be read is reported as no JSON.
- The output and the error output of a command are read as UTF-8, and a command of .NET is told to write UTF-8.
- A search leaves out every directory that tools write, in any case and at any depth. A directory whose name only starts like one of them is searched, and so is a directory of build output that is named for the search.
- A search finds a line in a file whose name starts with a dot.
- A search takes a file as its path, leaves out a named file that the agent may not read, names every hit by its path in the workspace, and names a path that does not exist as the model named it.
- Reading a directory, reading a file that does not exist, listing a file and listing or analyzing a directory that does not exist are answered with what the path is, which tool takes it, and the path as the model named it.
- A tool that does not exist is answered with the names of the tools that exist, and with a sentence of its own when there is none. The permissions refuse nothing about such a call in any mode, the user is not asked, and the audit log says that no tool has the name.
- A session keeps a search of the documentation once, with its latest result, and what was verified still holds.
- The tool that searches the documentation is wrapped for a coding task: a search that succeeded is kept with its arguments on one line, with its result with line feeds, and both within a limit. A search that failed or was refused is not kept.
- The evidence for the reviewer says that nothing was looked up, holds every search with what it returned, and holds the first ones of many with the number of the rest.
- The reviewer is told that its evidence holds what the author looked up, and how to judge by it.
- A review that its reviewer calls incomplete is reported with what the reviewer found missing: on one line, within a limit, the first ones of many. A reviewer that names nothing leaves the report that the review is not complete.
- A final answer that is not accepted ends the run when it is the third iteration in a row without a successful tool call, alone or together with tool calls that failed. A tool call that succeeds in between lets the run go on. The refusal of an answer ends with how the work goes on.
- A reply is recognized as a tool call in another form by a tool of the agent that it names in markup or in JSON, in the forms of several tool protocols, and by a block whose name is almost that of a tool call, is not closed, or does not start on a line of its own. A final answer that only mentions tools is none. Such a reply is answered as a tool call that cannot be read, and three in a row end the run.

## Replay of the validation rounds

The workflow `Replay` replays the recordings of the validation rounds on the agent of a branch, when it is started by hand. It is no part of the CI of a push or a pull request: a round builds and tests the repositories of up to nine runs, and the defects that the rounds showed are tested on every push by the regressions.

- **Every run is compared with `evaluation/validation/replay-reference.json`**: whether it passes its checks, how it ends, and whether its task was continued. A run that differs in one of them fails the workflow, and the summary of the run names it.
- **A run with its expected outcome after another number of iterations or model calls** took another way to it. The workflow warns and does not fail.
- **The reports, results, events and recordings of the replayed runs** are uploaded with the run of the workflow.
- **The script of the workflow** is `.github/scripts/replay-reference.ps1`. It runs on Windows PowerShell 5.1 and on PowerShell 7, so a developer can run it on a machine where the solution is built:

  ```powershell
  ./.github/scripts/replay-reference.ps1 -Output ../replays -Rounds "blind-3-paired"
  ```

## Coverage

- Line coverage: 100%
- Branch coverage: 100%

The job of every system in CI measures the coverage, shows it as a notice, and fails below these values: on Ubuntu, on Windows and on macOS. On Windows the tests that need the privilege to create a link to a file are skipped, and other tests cover the code that they reach.
