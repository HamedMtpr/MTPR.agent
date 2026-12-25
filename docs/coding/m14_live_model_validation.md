# M14 — Live Model Validation: Coding

- [Back to index](index.md)

## Scope

M14 finds out how well the agent works with a real language model. Up to M13 every test of the agent was written by a developer who knew the code of the agent: the answers of the model were the answers that the agent handles well. M14 adds a tool that runs tasks with the agent as a host assembles it, lets any source answer its model calls, and checks what the agent left behind without asking the model whether it did well. A real model answers through the provider simulator of M13, so the validation needs no key and costs nothing.

The tool is the first host of the agent in the repository. The agent itself changes only where a run with a real model, the verification of a provider or the simulator showed a defect.

| Roadmap deliverable | Design |
|---------------------|--------|
| Evaluation runner | A console program that runs a scenario with one command through the production composition of M12; see [The runner](#the-runner) |
| Scenario set | Small repositories, each with a task, settings and checks; see [Scenarios](#scenarios) and [Checks](#checks) |
| Quality report | The result of every run as a file, and a report of all runs of a directory; see [Results and the report](#results-and-the-report) |
| Validation with a real model | A responder answers through the provider simulator, and the one that counts answers blind; see [Where the answers come from](#where-the-answers-come-from) |
| Provider verification | A command that sends what a provider sends to its real service and shows the answer; see [Provider verification](#provider-verification) |
| Fixes for what the live runs show | Changes of the agent, each with the recording that shows its defect; see [What the validation changed in the agent](#what-the-validation-changed-in-the-agent) |
| Documentation | This document for contributors, the [operations guide](../operations/m14_live_model_validation.md) for whoever runs the scenarios, validates with a responder or reads the report, and the [testing guide](../testing/m14_live_model_validation.md) |

## Concepts

- **Scenario**: a small repository with a task for the agent, the settings of the agent for that task, and checks.
- **Check**: a question about what a run left behind that is answered without the model: do the tests pass, is a file as expected, was a call refused.
- **Run**: one execution of a scenario, in a directory of its own.
- **Source of answers**: who answers the model calls of a run: a responder, a recording, or the service of a provider.
- **Responder**: who writes the answers of a model by hand: an assistant on a real model, a person or a program. The term is the one of M13.
- **Blind responder**: a responder that sees the requests of the agent and nothing else of the repository.
- **Sample**: a script of answers that solves a scenario. It shows that the scenario can be solved and that its checks accept a solution.
- **Regression**: a recording that shows a defect, with a test that replays it.
- **Result**: what a run did and what its checks found, as a file next to the run.
- **Report**: the results of all runs of one or several directories as a document.
- **Probe**: a request that a provider would send, sent to the real service to see what comes back.

## The runner

- **A console program beside the sources of the agent**, next to the provider simulator. The agent does not refer to it, and it is not shipped.
- **The first host.** The runner does what a host does when it starts: it reads the configuration files and the environment variables of M12, creates the command runner in its sandbox, the audit log and the production options from them, and assembles a coding runner or an engineering runner. Nothing of the agent is replaced by a test double, so a run uses the permissions, the limits, the retries, the audit log and the measurements that a user of the agent gets. Since M15 the session host does this assembly for every host, and the runner opens a session of it, or with `--through-service` a session of the agent service; see the [coding guide of M15](m15_agent_service.md#the-evaluation-runner).
- **One command runs a scenario.** The command names the scenarios and the source of the answers. Everything else has a default, including the place of the runs, which lies outside of every repository.
- **A run has a directory of its own** with the workspace, the settings, the audit logs, the state of the task, the events, the result and the recording of its model calls. A directory that holds something is never used for a run, so no run replaces another one.
- **The directory is closed off.** A workspace is a copy of the repository of the scenario, and it must build as the scenario was written wherever the runs lie. A package configuration and empty build files in the directory of the runs keep the build files of directories above it out, and send every restore to the package cache of the machine. A run therefore needs no network, and it cannot be changed by a file that happens to lie above it.
- **The workspace starts as a Git repository with one commit.** The agent needs a repository for its review and its Git tools, and the commit is what the checks compare the workspace with after the run.
- **The settings lie next to the workspace, not inside it**, where the agent cannot change what it may do. They are layered as M12 layers the files of a host: what all scenarios share, what the scenario sets, and what only the host knows, such as the model and the place of the audit log.
- **The agent gets the repository and the task, and nothing else of the scenario.** The description of the scenario, the files of its checks and its sample stay outside the workspace.
- **What a model reads does not name the scenario.** The path of the workspace is part of what the tools return, the history of the workspace is read for the model, and a responder is shown the name of the run with every request. A name such as `denied-call` says what a run is about to show, and a model that reads it can act on the name instead of on the task. Where a responder or a service answers, the runs are therefore numbered, and the result says which scenario a number stands for. A recording answers whatever it is asked, so its runs keep the names of their scenarios, which is what a person looks for. In every run the first commit of the workspace looks like the first commit of any repository.
- **A task with a kind is an engineering task** of M11, with a checkpoint next to the workspace. Any other task is a coding task. Every run keeps its checkpoint in its own directory, so the tasks of all runs share one identifier, which says nothing about the scenario.
- **A task that a limit stopped is continued once**, when the scenario says with which settings. The runner then starts a new run, which reads the settings again with those of the continuation, and continues the task from its checkpoint, which is what a host does for a user who decides to go on. Before M15 the runner started a new host and a new runner for it; since M15 the new run works in the same session.
- **The user of a scenario is a setting.** Whatever the permissions leave to the user is approved, or refused when the scenario says so. Every question is counted.
- **The knowledge of the workspace** of M10 is part of a run unless the scenario turns it off. Documentation of a scenario that lies outside of its workspace is reachable through the knowledge tools only.
- **Exit codes tell four outcomes apart**: every run passed, a run did not pass, the command could not do its work, and the command line cannot be understood. A script can therefore tell a failed scenario from a broken installation.

## Scenarios

- **A scenario is a directory**: a description, the repository that the agent works in, and the files of its checks. Its name is the name of the directory.
- **Every scenario is a complete small repository**: a library, a test project and a solution, with the packages and the versions of this repository. The agent finds what it would find in a real project, and a build or a test run is fast.
- **The task is written as a user writes it.** It names what the tests of the scenario need: the name of a class, the signature of a method. It does not name the steps.
- **A scenario states what it shows.** The set has one scenario for each kind of work that the milestone names: an answer without a change, a feature with its tests, a bug fix, a refactoring, test generation, a change in several files, a task that needs the knowledge tools, a call that the permissions deny, and a task that is continued after a limit. Later milestones added the scenarios of their work: M17 the routine that a workflow does as well, and D2 two conversations, one of questions and one that changes the code twice.
- **The settings of a scenario change single settings** of the settings that all scenarios share. The shared settings let the agent change files and run the build, the tests and the evaluation of a project without asking, so that a run needs no user for its ordinary steps.
- **Scenarios are data.** A new scenario needs no code, and the checks that exist are described by their fields.

## Checks

- **A check never asks the model.** What the model says about its own work is not evidence. A check looks at the workspace, at the outcome of the run and at the audit log.
- **Tests that the agent never saw.** The files of a check are laid over a copy of the workspace, and the tests of the copy run. A feature passes when the tests of the scenario pass against the code of the agent, whatever the agent named its own tests.
- **Tests that have to fail.** For generated tests, the copy gets a version of the production code with a defect. The check passes when at least one test fails, so tests that assert nothing do not pass.
- **A copy, not the workspace.** A check never changes what the agent left, so every check sees the same state and the workspace stays as evidence.
- **Unchanged files** are compared with the commit from before the run. A change that the agent committed counts, and ignored files do not.
- **An answer is checked for facts.** A task whose product is an answer names something that only reading the repository yields, such as a number that the code calculates.
- **A refused call is read from the audit log**, which records every call with the decision of the permissions.
- **Two checks belong to every scenario**: the agent ended the run as completed, and the audit log of the run verifies. A run that did the work and never completed does not pass, and a run whose record cannot be trusted does not pass either.
- **A check says what it found**, in a sentence that the report shows.

## Where the answers come from

| Source | How the calls are answered | Used for |
|--------|----------------------------|----------|
| Responder | The runner starts a provider simulator and waits. Somebody reads every request and writes its answer | A validation with a real model, without a key |
| Recording | The simulator answers from a recording, in the order of its answers | Samples, regression tests, and a run that is repeated without a model |
| Service | The provider sends its calls to the address of its service | A baseline with real tokens and prices, and a local server |

- **The agent calls a provider in every case.** With a responder and with a recording the provider gets the address of the simulator, so its real HTTP code runs. The agent cannot tell the three sources apart.
- **One simulator serves all runs of a command**, each in a run of its own, and the model calls of every run are written as a recording next to it. A run with a responder is therefore kept and can be replayed.
- **A run against a service is recorded as well**, since D2, because it is the run that costs something. No simulator stands in between, so the runner reads the requests on their way to the service, with the protocol of the simulator that reads them where it stands in for that service, and takes the answers from the provider. The recording therefore has the form of the others and is replayed like them. The key of the service lies in the headers of a request, of which nothing is kept.
- **A replay is not strict.** The answers of a recording are supplied in their order whatever the agent asks, because the output of a build differs from machine to machine. A request that departs from the recording is noted in the store of the simulator.
- **Patience is a setting.** A responder needs minutes where a recording needs none. The simulator waits as long as the command says, and the provider waits a little longer, so that a responder who is late is told so by the simulator and not by a broken connection.
- **The key of a service comes from an environment variable** and never from the command line. The variable has to be one that the agent treats as a secret, so that the key is removed from everything that the agent sends to the model and records.

### The blind responder

- **A responder that knows the agent answers better than a model does.** It knows which tool call the parser reads, which target the completion check accepts and which sentence a check looks for. Such answers show that a scenario can be solved, which is what a sample is for.
- **The responder that counts sees the requests and nothing else.** It gets the two commands of a responder and a short set of rules: the request is all it knows, the answer is the text of the model, and what it wants to know about the workspace it asks for through a tool call, as a model behind a service has to.
- **A request holds the task and the repository, and no name of the scenario.** The runner gives the agent nothing else that it could pass on: not in a path, not in the history of the workspace, and not in the identifier of the task.
- **A blind run is evidence about the agent**: about its instructions, its tool call format, its workflows and its messages. Where a blind responder goes wrong because the agent told it too little or the wrong thing, the agent has a defect.
- **A chat window is a responder with a person in between.** A model that has no API for the developer is reached through its chat application. A relay hands every request to the person for the chat and takes the answer back, and changes neither. The first request of a conversation says in one paragraph what the text is; everything else is the text of the agent. Such a responder is blind in what it reads, and it is a model inside an application with instructions and tools of its own.
- **The runs are few.** They show defects and what the agent can do. They give no rate.

## Results and the report

- **A result is a file next to its run**: the checks with what they found, the status and the final answer, whether the task was continued, what the run used, and the calls of every tool.
- **What a run used comes from the agent.** The iterations, the model calls, the retries, the tokens, the cost and the durations are the report of M12, summed over the runs of a task that was continued. The tool calls and how they ended are read from the audit log, and the questions to the user are counted where they are answered.
- **Two numbers show where a model and the agent do not understand each other**: the tool calls that the agent could not read, and the answers without a tool call that the agent did not accept as final because the task was not complete. A tool call in the markup of another protocol counts as the first.
- **Estimates are marked.** Where the simulator answered, the tokens are the estimate of four characters for a token, and no cost is known. The report marks such numbers.
- **The report is Markdown** and is written from the result files alone, so it can be written again at any time and for any set of directories: the scenarios with their runs, one line for every run, every check that did not pass with what it found, and the tools with their calls.
- **A rate needs several runs.** The report gives one only for a scenario that ran more than once.
- **The duration of a run with a responder includes the responder.** The report says so.

## Provider verification

- **A provider is written from the reference of its service**, and the simulator of M13 from the same reference. A probe compares the provider with the service itself.
- **A request without a key costs nothing.** A service refuses it, and how it refuses says two things: that the address is the address of the service, and that the service reports a failure in the error format that the provider reads.
- **With a key, a second request is answered and charged.** It shows the answer, the reason of its end and the usage that the service reports.
- **The probe sends what the provider sends**: the same path, the same headers and the same body, built by the provider itself and captured on its way out. A probe that built its own request would compare something else.
- **What was compared, and when, is written down** in the operations guide, next to what was not compared yet.

## What the validation changed in the agent

Each defect that a run showed has a recording that shows it and a test that replays it. The defect that was found while the search was changed has tests of its own.

| What showed it | Defect | Change |
|----------------|--------|--------|
| The simulator of M13 | A message was built with the line ends of the system that the agent ran on, and a file of Windows reached the model with carriage returns | A conversation keeps every text with line feeds. A file keeps its own line ends |
| The verification of the first provider | A failed model call was reported with its status alone, although the service says what is wrong | The failure carries the message of the service, on one line and within a limit |
| The simulator of M13 | The Google provider read the wait of a busy service from a header, and the service names it in the body of its error | The provider reads the delay of the error, and a header still comes first |
| A run with a real model | An agent that only reads got the coding workflow as its instructions, and built, tested and reviewed against its permissions | In the read-only mode the instructions describe a run that ends with an answer |
| A run with a real model | The workflow did not say which target a change of source code needs, and the completion check refused the solution after the review | The workflow names the target: the same for the build and the tests, and a project after a change of source code |
| A run with a real model | The independent reviewer called what the permissions forbid an unmet requirement, which the agent could not resolve | The reviewer is told which calls the host refused and reports what they left undone as a warning |
| A run with a real model | The changes reached the reviewer with a code of six characters for many characters of a diff, and a review in a code fence could not be read | The request keeps the characters of a change, and the answer is read from its first brace to its last one |
| The first blind round | The output of a command was read with the code page of the console of the host. On Windows a letter outside of ASCII reached the model as other characters | The output of every command is read as UTF-8, and the tools of .NET are told to write it |
| The first blind round | A search went through the files that a build writes, and they filled its hits | The search does not enter a directory that tools write. It uses the names that the analysis of the repository uses, and searches such a directory when it is named |
| The change of the search | The search skipped hidden files, which on Linux and macOS are all files whose names start with a dot | The search reads them, as the analysis of the repository does |
| The second blind round | The independent reviewer found no sign that the documentation of the task was looked up, and called its input insufficient. No change could resolve that | A session keeps every search of the documentation with what it returned, and the evidence of the reviewer holds them |
| The second blind round | The author was told that the review was not complete, and not what the reviewer found missing | A review that its reviewer calls incomplete is reported in the words of the reviewer |
| The second blind round | A model that could not go on gave its final answer again and again, and the loop refused it in the same words up to the iteration limit | An answer that is not accepted counts as an iteration without a successful tool call. The run ends with what is missing when the limit of such iterations is reached |
| The second blind round | A tool call in the markup of another tool protocol was taken for a final answer | A reply that names a tool of the agent in such markup, or that holds a block named almost like a tool call, is answered as a tool call that cannot be read |
| The second blind round | A tool that does not exist was answered with its name alone, or by the permissions | The answer names the tools that exist. The permissions decide nothing about such a call, and nobody is asked to approve it |
| The second blind round | A path that names a directory where a file is expected, or a file where a directory is expected, was answered in the words of the system, with the full path of the workspace | The tools that take a path say what the path is and which tool takes it. A search takes a file as well, and names every hit by its path in the workspace |

- **The agent is told what its permissions mean before it acts.** Instructions that contradict the permissions cost iterations at best. Three iterations of refused calls in a row end a run as failed, so a model that follows its instructions carefully was closer to a failure than a careless one.
- **The reviewer judges the changes, and the host knows what the agent may do.** A reviewer that does not know of a refusal reports what is missing as a defect, the agent cannot resolve it, and a model under that pressure looks for another way to make the change. Telling the reviewer removes the reason.
- **A refused call is kept by the session for the run in which it was refused.** It is not part of a checkpoint. A task that is continued tells its reviewer of the calls that its current run was refused.
- **An answer of a model is read for what it holds.** A model puts JSON into a code fence or adds a sentence to it whatever its instructions say. What the object has to hold is unchanged: a review that is incomplete or has an invalid finding is still refused.
- **The output of a command is UTF-8, whatever console the host has.** A host with a console hands its code page to the commands that it starts, and a host without one does not, so the same agent read the same output in two ways. The tests of the agent run inside a test process, without a console, and never saw the difference. The regression test therefore starts the program in a process of its own.
- **A search looks where the analysis looks.** One list names the directories that tools write: the data of Git and of editors, build output and installed packages. The walk over the repository and the search both leave them out, so a file that the analysis does not list is not found by a search either.
- **The reviewer is given what the author found, not only what the author did.** A task can name documentation that is no part of the changes. A reviewer that judges by the changes alone cannot tell whether the rules of such a task were read, and a careful one says so. Every search of the documentation is kept with what it returned, and the reviewer judges such a requirement by it. Other things that the author read are not passed on: a file of the workspace is as large as it is, and a search returns a few sections within a limit.
- **A reviewer that cannot judge says why, and the author hears it.** An incomplete review blocks completion. A block that names no reason leaves the author with nothing to do, which is how the run of the second round ended. The words of the reviewer are the only thing that the author can act on.
- **A run that makes no progress ends.** The loop has always ended a run after a number of iterations without a successful tool call. A final answer that is not accepted is such an iteration: nothing was done, and the next answer is likely to be the same. The run ends as failed and says what the task lacks, so that a user sees the reason and not an iteration limit. The price is a model that would have gone on later: one run of the second round passed after nine such answers, and its replay on the agent after the fix ends at the third. The number is a setting of the agent, and it is the same for every kind of iteration that achieves nothing.
- **A reply is a tool call or a final answer, and the model has to know which one it was taken for.** A model that is trained with another tool protocol sometimes writes its calls in that form. Taken for a final answer, such a reply is refused for what the task lacks, which says nothing about its form, or accepted, where nothing is lacking. The agent does not execute a call in another form: it would have to guess the arguments. It says that nothing was executed and repeats the form in one sentence. Since D2 it says so as well for such a call beside calls that it reads and executes.
- **A tool answers a mistake in the words of the workspace.** A model reads a refusal as a fact about its task. The words of the system for a directory that is read as a file are that the access is denied, with a path of the machine. The tool says what the path is, which tool takes it, and names it as the model did.

## Composition

A test runs a command of the evaluation in its own process, with an environment of its own, and reads the result that the run wrote.

```csharp
var environment = new EvaluationEnvironment(
    CurrentDirectory: repositoryRoot,
    DataDirectory: Path.Combine(directoryOfTheTest, "data"),
    Variables: new Dictionary<string, string>(),
    TimeProvider.System);

using StringWriter output = new();
using StringWriter error = new();

var code = await EvaluationCommandLine.RunAsync(
    ["run", "add-feature", "--replay", "evaluation/samples", "--output", runs],
    output,
    error,
    environment,
    cancellationToken);

var result = RunResult.Load(Path.Combine(runs, "add-feature", RunResult.FileName));
var requests = Recording.Load(Path.Combine(runs, "add-feature", "recording.json")).Exchanges;
```

A test that needs a responder starts the command, reads the address of the simulator from its output, and answers through the client of the simulator, as the tests of M13 do.

| A test or a tool uses | For |
|-----------------------|-----|
| `EvaluationCommandLine`, `EvaluationEnvironment` | Running a command with its output, its error output, and the directory, the variables and the clock that it sees |
| `ScenarioCatalog`, `Scenario` | Finding the scenarios of a directory and reading one |
| `RunResult`, `RunUsage`, `CheckOutcome`, `ToolCount`, `ModelDescription` | Reading what a run did, what its checks found and who answered |
| `QualityReport` | Writing the report of a set of results |
| `ProviderProbe`, `ProviderCatalog` | Comparing a provider with a service, and creating a provider by its name |
| `Recording`, `RecordedExchange`, `SimulatedAnswer` of the simulator | Writing a script of answers and reading the requests of a run |

## Design decisions

- **A console program, not tests.** A validation with a responder takes hours and waits for somebody. A test that waits for a person is no test, and a developer who wants to see what the agent does with a task wants a command. The tests replay what the program recorded.
- **The production composition, not a test composition.** The question of the milestone is how the agent behaves for a user. A run that left out the permissions or the sandbox would answer another question, and the first runs showed defects exactly there.
- **The provider simulator, not a model inside the agent.** A responder that answered inside the process of the agent would skip the provider. Through the simulator the validation also runs the HTTP code, and its recording is the regression test.
- **Checks that do not rely on the model.** A model that reports success is not evidence of success. Hidden tests, defective versions of the code, and the audit log are.
- **A blind responder.** The responder that wrote the samples knows the agent, and its answers pass. Only a responder that reads nothing but the request shows what the instructions are worth.
- **Samples next to scenarios.** A scenario without a known solution can be unsolvable, and a check without a passing run can refuse every solution. A sample is the proof for both, and it runs with the tests.
- **A regression is a recording.** A defect that showed in a conversation is described best by that conversation. The test that replays it fails on the old code for the reason that the run failed.
- **Runs outside of the repository.** A run builds, tests and writes logs. Inside the repository it would be found by the build of the repository and by its tools.
- **One directory per run, never reused.** A validation is done in several sittings. A run that replaced an earlier one would lose evidence.
- **Numbers for the runs that a model reads.** A directory that is named after its scenario is convenient for a person and tells a model what is expected of it. A blind responder that reads `denied-call` in every path is no longer blind to what its run is about. The convenience is kept where nobody reads: in the runs of a recording, and in the output of the command, which names the scenario next to the number.
- **Results as files, the report from the files.** The runs of a validation are added over days. A report that is computed from files can be written again for any set of them.
- **No rate from few runs.** One run that passed says that the agent can do the task. A percentage of nine runs would look like a measurement.
- **Small repositories in C#.** A scenario has to build and test in seconds, in CI, on three systems. What a small repository cannot show is named in the limitations.
- **The same exit code for a failed run in every source.** A scenario that does not pass is a result, not an error of the tool.

## Limitations

- An answer that comes through a responder is not the answer of the service of a provider. The instructions reach the responder as a text, an assistant that answers has instructions of its own, and nothing is known about the real tokens and their price.
- The limits and the failures of a real service are simulated in a run with the simulator, not met.
- The runs of a validation are few. They show defects and what the agent can do, and they give no rate.
- A replay supplies the answers of a recording in their order. After a change of the agent that makes it ask something else, a recording still answers what it was asked before.
- A scenario is a small C# repository. Large repositories, other languages and public benchmarks are not part of the set.
- A run takes its packages from the cache of the machine. A package that the agent adds on its own is not found.
- One run is active at a time, and one responder answers.
- A rule of the permissions that protects a path holds for the file tools. A command that the permissions allow or that the user approves can still change the file: a run with a real model changed a protected file with `git apply`. The check for unchanged files shows such a run; the agent does not prevent it. How to restrict commands is described in the [operations guide of M12](../operations/m12_production_readiness.md#choosing-permissions).
- The calls that a run was refused are not kept in a checkpoint.
- The independent reviewer is given the task, the change, what was verified and what a search of the documentation returned. It does not see what the agent read in any other way. The searches of a run are not kept in a checkpoint, as its refused calls are not.
- The coverage reports the field of a `const decimal` as a line that never ran, and the tool for untested code names it. A model that follows the tool changes code that needs no change.
- A limit that is used up while the independent reviewer is asked is first reported to the model as a review that failed. The run ends with the limit at its next step.
- The requests of the first blind round named the scenario to the responder. Its runs show that a real model and the agent understand each other; they are weaker evidence of what a model does when it does not know what is looked at.
- A model in a chat application answers with the instructions and the tools of that application around it. In the second blind round one model called no tool of the agent for nine answers in a row: it looked for them among the tools of the application, and it built and tested in a sandbox of the application.
- A final answer that quotes a tool call of the agent in JSON or in markup is answered as a tool call that cannot be read.
- The fixes after the second blind round were confirmed by replays and by a third blind round. That round confirmed the fix of the review twice. The mistakes that the other three fixes answer did not occur in it, so those fixes rest on their regression recordings and on the replays.
- The provider verification compared the address and the refusal of a request without a key. The usage, the wait of a busy service, its time limit and its streams need a key and are not compared yet.
