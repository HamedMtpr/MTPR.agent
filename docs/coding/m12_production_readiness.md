# M12 — Production Readiness: Coding

- [Back to index](index.md)

## Scope

M12 prepares the agent for real use: for work on repositories that nobody reviewed first, for hours without a person watching, and with a provider that is paid by the token and that fails now and then. The agent of M1 to M11 stays as it is. A host that asks for it gets seven things on top of it:

- **Permissions** that decide for every tool call whether it runs, runs after the user approved it, or does not run.
- **A sandbox** for the commands that the agent starts: which programs may run, where they start, what they see of the environment, how long they run and how much of their output is kept.
- **Limits** on the time, the model calls, the tokens, the cost and the tool calls of a run.
- **A report** of what a run used, with the cost of its tokens, and measurements that a host can collect.
- **Recovery** from model calls that fail for a passing reason.
- **An audit log** that records what the agent did, in a form that shows later whether the record was changed.
- **A configuration** that is read from files and from the environment, and that is checked as a whole before the agent starts.

Three things change for every host, also without asking for anything; see [What changes for every host](#what-changes-for-every-host).

| Roadmap deliverable | Design |
|---------------------|--------|
| Security model | What is trusted and what is not, and the layers that stand between the model and the machine; see [Security model](#security-model) |
| Sandbox execution | The conditions under which every command starts, and a place for an isolation of the operating system; see [Sandbox for commands](#sandbox-for-commands) |
| Permission system | Four modes and rules that allow, ask or deny by tool, by kind of access and by path or command; see [Permissions](#permissions) |
| Resource limits | A budget per runner that is checked before every model call and every tool call; see [Resource limits](#resource-limits) |
| Audit logging | One file of entries that each carry the hash of the entry before; see [Audit log](#audit-log) |
| Cost/token tracking | The tokens that the provider reports, the prices that the host gives, and a report with every run; see [Usage and cost](#usage-and-cost) |
| Performance monitoring | Counters and durations of model calls, tool calls, commands and runs; see [Measurements](#measurements) |
| Robust error recovery | Retries with growing waits, outcomes instead of exceptions, and tasks that are continued after a limit; see [Error recovery](#error-recovery) |
| Configuration management | Files in a fixed order, environment variables on top, one check that names every problem; see [Configuration](#configuration) |
| Documentation | This document for contributors, and guides for the people who [deploy](../deployment/m12_production_readiness.md), [operate](../operations/m12_production_readiness.md) and [monitor](../monitoring/m12_production_readiness.md) the agent |
| End-to-end test suite | Runs of the agent as a host assembles it, on a real project; see the [testing guide](../testing/m12_production_readiness.md) |

## Concepts

- **Production options**: what a host passes to get the parts of this milestone: permissions, limits, retries, prices, an audit log, secrets, the instruments for the measurements and a clock. Each part is optional.
- **Access**: what a tool call does to the machine: it reads, it writes, it executes, it changes only the state of the task, or it is the call of a tool of an extension.
- **Decision**: what the permissions say about a call: allow, ask or deny.
- **Mode**: what happens to a call that no rule describes.
- **Rule**: a decision for the calls of a tool or for the calls with a kind of access, optionally only for the calls whose subject matches a pattern.
- **Subject**: the part of a call that a pattern is compared with: a path, a command line, or an operation of Git.
- **Sandbox**: the conditions under which the commands of the agent start.
- **Launcher**: a program of the host that starts every command inside an isolation of the operating system.
- **Budget**: what one runner used so far, compared with its limits.
- **Report**: what a runner used and where its time went, as part of the outcome of a run.
- **Secret**: a value that the host knows and that must not leave the agent.

## Security model

### What is trusted

- **The host and the user are trusted.** They choose the workspace, the configuration and the answers to approval requests.
- **The model is not trusted.** Its output decides which tools are called with which arguments, and it can be wrong or be led astray by what it reads.
- **The content of the workspace is not trusted.** A repository can contain text that reads like an instruction, links that lead somewhere else, and build files that run programs. Nothing in the workspace can widen what the agent may do: the configuration, the extensions, the checkpoints, the memory and the audit log all lie outside of it.
- **A command runs code of the workspace.** A build and a test run execute what the repository contains, with the rights of the user who started the agent.

### Layers

| Layer | Holds for | What it does |
|-------|-----------|--------------|
| Workspace confinement | Every agent | A file tool reaches no file outside the workspace, also not through a link |
| Command policy | Every agent | A command line starts with a program that the host listed |
| Approval | Every agent | The user sees what a changing call is about to do before it happens |
| Permissions | Production options | A call is allowed, left to the user or denied before it reaches its tool |
| Sandbox | A command runner with sandbox options | A command is one of the listed programs, starts inside the workspace and sees only the listed environment |
| Secrets | Production options | The values of the secrets are removed from what the model, the execution log and the audit log receive |
| Limits | Production options | A run stops when its time, its calls, its tokens or its cost are used up |
| Audit log | Production options | What happened can be examined later, and a changed record is noticed |

No layer relies on the model to behave. A call that a layer refuses comes back to the model as a result that says why, so that the model can go on in another way.

### What the layers do not do

- They do not isolate a command from the machine. Without a launcher a build runs with the rights of the user and can read and write what the user can.
- They do not judge the intent of a change. A model that is allowed to write can write something wrong; the build, the tests and the review of M5 and M7 are what stands against that.
- They do not make the code of an extension safe. An extension runs inside the process of the agent, as described in M8.

## What changes for every host

1. **Links do not lead out of the workspace.** A path is accepted when the place that it really names lies inside the workspace. Before, a path was compared as text, so a link inside the workspace could name a file anywhere. The search for text and the walk over the files of the repository do not follow links.
2. **A command cannot wait for input.** Its input is closed when it starts, and Git is told not to ask for a user name or a password. Before, a command that asked a question waited until its time limit.
3. **A run ends with an outcome.** A model call that fails in a way that the provider did not announce, such as a broken connection, an answer that does not arrive in time or an answer that cannot be read, ends the run as failed. So does an unexpected error inside the loop. Before, such a failure left the run as an exception, and the state of an engineering task was not saved with it.

## Workspace confinement

- **The real place counts.** Every link on the way of a path is replaced by its target, also the links in the target of a link, and the result has to lie inside the real place of the workspace. A link that stays inside the workspace is accepted, and so is a workspace that is itself reached through a link. `PhysicalPath` follows the links one after the other. On Windows the system names the place behind a link. On Linux and macOS a `..` in the target of a link steps back, since D2, from the place that the links before it lead to, as the system does it. Before, it stepped back in the text: where `shared` is a link that leads out of the workspace, a link to `shared/../notes.txt` counted as a link to the `notes.txt` of the workspace, and the system read another file.
- **The case of a letter.** Next to a workspace `Project` there can be a directory `project`. Whether the two names lead to one directory is decided by the file system, since D2. Where it keeps both, a path into the other directory is outside of the workspace and is refused. Where it finds one directory by both names, both name the workspace. Before, Windows and macOS always took the other directory for the workspace, so a file tool read and wrote in it. Everything else that has to lie inside or outside of the workspace is asked in the same way: the directory in which a command starts, and the audit log, the checkpoints and the memory. Only the directories above the root of the workspace are read for the answer, and never the place that the path names. [Which paths are one](m11_autonomous_software_engineering.md#which-paths-are-one) describes how names are compared inside of the workspace.
- **A circle has no place.** When the links of a path lead in a circle, a tool fails with this reason. More than 63 links on one way count as a circle, because no system follows more of them.
- **Places without a name of their own.** Windows names some places only by the link that leads to them: what a link on a share leads to outside of the share, and a drive without a letter. Such a link counts as a drive of its own. A workspace does not hold what lies behind it, although the text of the path says so, and a workspace that is opened through it holds what lies there. The names of all other places on a share are complete, because `PhysicalPath.Restored` puts back what .NET cuts off, so a workspace on a share is confined like every other one.
- **A link is refused as a whole.** A link that leads out of the workspace cannot be read, written, listed, moved or deleted through its name, whether its target exists or not.
- **Walks do not follow links.** The search for text and the walk over the files of the repository, which the analysis, the knowledge of M10 and the package tools of M11 use, skip every link, to a directory and to a file. What a link names inside the workspace is found at its own place. A walk that followed links could read, and through the package tool change, files of another project. A search that is told to start at a link goes on at the place behind it and names the files by this place.
- **A name of a stream is refused.** On Windows a colon after the drive names a stream of a file or of a directory, and `.git::$INDEX_ALLOCATION` is the directory `.git` itself. Since D2 every file tool refuses such a path, and a path with a null character on every system. On other systems a colon is a character like any other.
- **The data of Git.** With production options a file tool never writes below a `.git` directory, whatever the rules say. Git runs the programs that it finds there, so a file written there would be a command that no policy saw. The Git tool keeps working, because Git changes its own data. This holds for every name that a call has for the directory: in upper or lower case, by the short name of Windows and, since D2, through a link that leads there and with characters without a width, which a file system of macOS overlooks.
- **What Git starts by itself.** Git starts programs that a configuration names and the hooks of a repository, and the agent asks nobody before it reads the state of a repository. So since D2 every command of Git gets settings of the agent, `GitSettings`. Files in the root of a workspace that look like the inside of a repository are not used as one (`safe.bareRepository=explicit`); without a repository of its own a workspace would be read with the configuration that lies there, and the agent can write such files. Git knows this setting since version 2.38, and an older one ignores it. `git status` and `git diff`, which write down what they learned about the files, run no hook (`core.hooksPath`), because a repository can keep its hooks in the working tree. The commands that change the repository run its hooks as before.

## Permissions

### Access

Every tool call has one kind of access. It is known before the call runs, from the name of the tool and, for Git, from the operation.

| Access | Calls |
|--------|-------|
| Read | Listing, reading and searching files, the analysis of the repository, the knowledge tools, the untested code, the packages, and the Git operations that only read: status, diff, log, show, blame, branch and summary |
| Write | Writing, editing, moving and deleting files, changing a package version, the other Git operations, and a tool of an extension that says that it changes files |
| Execute | Running a command, a build and the tests, and the evaluation of a project for the completion check |
| State | The plan, the progress notes, the review, the completion check, the pull request description and the notes of the memory |
| Extension | A tool of an extension that does not say that it changes files, and a tool that is not known |

### Modes

| Mode | Read, State | Write | Execute | Extension |
|------|-------------|-------|---------|-----------|
| Default | allow | ask | ask | allow |
| Accept edits | allow | allow | ask | allow |
| Read only | allow | deny | deny | deny |
| Autonomous | allow | allow | allow | allow |

The default mode with no rules behaves like an agent without production options: every change and every command asks the user.

### Rules

- **What a rule is for.** A rule names tools by a pattern for their names, or it names a kind of access. It can have a pattern for the subject of a call, and it has a decision.
- **The subject.** For a file tool it is the path that the call names, relative to the workspace root and with forward slashes; a move has two. For a build, a test run and the verification of a change it is the path of the target. These tools read a backslash as a separator on every system, as MSBuild does, and since D2 the subject is read in the same way: a rule for `legacy/**` holds for the target `src\..\legacy\App.csproj` on Linux and macOS too, where such a target passed it before. When a link is on the way of a path, the place behind the link is a subject as well, since D2, so a rule holds for a file whichever name the call has for it. A path outside of the workspace is compared by its name alone: every tool refuses it for this name, and nobody looks for links there, because on Windows the look would sign the user in to a server that a model names. For a command it is the command line. For Git it is the operation. A rule with a pattern describes no call of a tool without a subject.
- **Files that a call does not name.** `update_package` is given the name of a package and finds the files that hold its version by itself. Since D2 the files that a built-in tool is about to change are compared with the rules for a path when the tool asks for the approval. A rule that asks or denies decides then as soon as it describes one of these files and restricts more than what was decided about the call. When it denies, no file is changed, and the model reads which rule describes which file. A rule that allows takes no part in this, so it makes no call easier. Before D2 the rule held only for a call that named the file with its `path`: an upgrade without one changed a file that a rule protected when the mode allowed it.
- **Patterns.** In a pattern for a path `*` stands for any characters of one segment, `?` for one of them and `**` for any number of segments. In a pattern for other text `*` stands for any characters. Letters are compared without case on every platform, so that a rule protects the same files everywhere.
- **The most restrictive rule decides.** Of the rules that describe a call, a rule that denies wins over one that asks, and that one wins over one that allows. Without such a rule the mode decides.
- **Allowing needs all, restricting needs one.** A rule that allows has to describe every subject of a call. A rule that asks or denies applies as soon as it describes one of them. A move out of an allowed directory is therefore not allowed, and a move into a denied one is denied.
- **Matching takes bounded time.** A pattern is matched without backtracking, so that no pattern and no path can make a decision take long.

### Asking

- **A built-in tool that changes something asks by itself**, as before, with a description of exactly what it is about to do. When the permissions allow the call, that request is answered without the user; when they leave it to the user, it reaches the user.
- **Any other call that is left to the user** is asked for before the tool runs, with the name of the tool and its arguments.
- **A request that belongs to no tool call**, such as the evaluation of a project during the completion check, is decided by its own name. A request under a name that the permissions do not know is decided like the start of a program: it is not approved just because nothing is known about it.
- **Requests of extensions** that the host started itself reach the user directly, as in M8.

### What a refused call looks like

- The model gets a result that says that the permissions do not allow the call, which rule or mode decided, and that it should not repeat the call.
- The call counts as a tool call of the run, and the execution log gets an event.
- An agent that keeps calling what is refused is stopped by the limit on iterations without a successful tool call, which exists since M3.

### Reading

- A rule can deny reading by path. The tool that reads a file is then refused, and the search for text skips the file.
- The rules for reading do not reach what other tools read on their own: the indexes of the knowledge, the output of Git and the output of commands. See [Limitations](#limitations).

### An agent that only reads

In the read-only mode the agent cannot build, test or review. A coding run that changed nothing has nothing to verify, so it completes with its answer. As soon as the run knows of a change, which a rule can allow, the criteria of M5 and M7 apply as in every other mode. Since M14 the instructions of such a run say so: they describe a run that inspects and answers, in place of the coding workflow, which a model would follow into calls that are refused.

## Sandbox for commands

The sandbox belongs to the command runner, because every command of the agent passes through it: the commands of the tools, of the review, of the completion check and of the knowledge.

- **Programs.** Only the listed programs start, by default the .NET SDK and Git. The command policy of M2 is checked first and decides about the command lines that the model writes; the sandbox is checked last and holds for every command, whoever asked for it.
- **Working directory.** A command starts in the workspace root or below it.
- **Environment.** A command inherits only the listed variables of the agent, by default what the operating system, the .NET SDK, NuGet, MSBuild and Git need. Everything else is removed, which includes the keys of the model providers. The host can add variables to the list and can give every command variables with a fixed value.
- **Time.** A command is stopped with its child processes when it exceeds its time.
- **Output.** Of each of the two output streams a bounded number of characters is kept in memory: the beginning and the end, with a note that says how much was removed in between. A build that prints without end cannot exhaust the memory of the agent.
- **Settings of earlier milestones.** The variables that keep build servers from outliving a build, that switch profilers off and that keep a command from asking for input are set last, so a host cannot remove them by accident.

### Isolation of the operating system

The agent does not isolate a process by itself. It offers the place where a host puts a tool that does:

- A launcher is a program with arguments. When one is configured, every command is started as an argument of the launcher.
- Two placeholders in the arguments are replaced: the workspace root and the directory that the command starts in. A launcher is given the directories that it opens to the command in this way.
- The list of programs and the check of the working directory are applied to the command, not to the launcher.

## Resource limits

| Limit | Counts |
|-------|--------|
| Duration | The time since the first model call or tool call of the runner |
| Model calls | The calls that were answered, including the calls of the reviewer |
| Tokens | The prompt and completion tokens of all model calls |
| Cost | The price of those tokens |
| Tool calls | Every call, including refused ones and the test run before the first change of an engineering task |
| Tool output | The characters of one tool result; of a longer result the beginning and the end are kept |

- **Checked between steps.** The limits on duration, calls, tokens and cost are checked before every model call and every tool call. What is running at that moment is not interrupted: the command has its own time limit, and a model call has the time limit of its provider.
- **A limit is an outcome.** A run that used up a limit ends with a status of its own and a summary that names the limit and what was used. It is not a failure of the agent.
- **A cost limit needs a price.** A host that limits the cost has to give the price of the model of the run. A cost that is not known cannot be limited, so the runner is not created. `AgentConfiguration.CostLimitProblem` says so before, for a host that shows its settings.
- **A budget belongs to a runner.** The model calls of every part of the agent count, not only the calls of the loop: the independent reviewer of M7 is a model call like any other.
- **Continuing after a limit.** The state of an engineering task is saved with the outcome. A new runner continues the task with a new budget, as after the iteration limit in M11.

## Usage and cost

- **Tokens.** The tokens of a model call are what the provider reports. When a provider reports none, they are estimated from the length of the text, and the report says that it contains estimates. An estimate keeps the limits working; it is not what the provider charges.
- **Prices.** The agent knows no prices. The host gives the price of a million input tokens and of a million output tokens for each model, in a currency that it names. A model identifier can end with `*` to stand for every model with that beginning, and the longest matching identifier wins.
- **Cost.** The cost of a run is known when every model that was called has a price. Otherwise it is reported as unknown, not as zero.
- **Report.** The outcome of a run carries the report: the duration, the model calls and the retries, the tokens and the cost, the tool calls and the commands, and the time that went into the model, into tools and into commands. It lists the usage of every model and the calls, the failures and the longest call of every tool.
- **In the execution log.** One event with the report in one line precedes the end of the run.

## Measurements

The agent publishes its measurements through the metrics of .NET, under one meter. A host collects them with a listener or with an exporter of its choice. Without one, measuring costs next to nothing, and nothing is sent anywhere.

- **What is measured.** Runs by status and their duration; model calls by model and outcome, their duration, their tokens by direction, their cost and their retries; tool calls by tool and status and their duration; commands by program and outcome and their duration; and the decisions of the permissions by decision and access.
- **Low cardinality.** The tags are names from fixed sets: a model, a tool, a program, a status. No path, no argument and no task is a tag.
- **One clock.** Durations are measured with a monotonic clock that the host can replace, which the tests do.

The names of the instruments are listed in the [monitoring guide](../monitoring/m12_production_readiness.md).

## Error recovery

- **Failures that pass.** A model call is tried again when the provider reports a timeout, too many requests, an overload or a server error, and when the call got no usable response at all: it was not sent, the connection broke, the answer did not arrive in time or could not be read.
- **Failures that stay.** A request that the provider rejects, for example for a wrong key or a request that is too long, is not tried again. It would fail in the same way.
- **Waiting.** The wait before the next attempt doubles with every attempt, up to a longest wait. When the provider says how long to wait, that time is used. A provider that asks for more patience than the host configured is not asked again: the call fails at once, because an earlier attempt would only fail too.
- **Providers say when to come back.** The providers of the shared OpenAI protocol, the Anthropic provider and the Google provider read the wait that a response asks for in its `Retry-After` header, as a number of seconds or as a date. Since M14 the Google provider also reads the wait that its service names in the body of an error.
- **A retry is visible.** Every retry is an event of the execution log with the reason and the wait, and the report counts the retries.
- **A stream is not started again.** What was already received cannot be taken back.
- **A run always has an outcome.** See [What changes for every host](#what-changes-for-every-host). The outcome is what the checkpoint of an engineering task keeps, so a task that failed for a reason outside of it can be continued when the reason is gone.

## Audit log

- **What is recorded.** Every event of the execution log, every model call with its tokens and its price, every failed model call, every tool call with its arguments, its access, the decision about it and its result status, every answer to an approval request with who gave it, every command with its arguments and its exit code, and the end of every run with what it used.
- **Who decided.** An approval is recorded as given by the user or by the permissions. A tool call is recorded with the rule or the mode that decided it.
- **One line per entry.** The log is a text file with one JSON object per line. An entry is written to the disk before the call that reports it returns. An entry that the disk refused is not written later: the log holds nothing back for the next entry or for its end, and what a failed write left is taken away by the next entry or by the closing of the log. Otherwise the log could name a step that the agent did not take, two entries could have one number, and the last line could be a part of an entry. A log without an entry leaves no file.
- **A chain.** Every entry carries its number, the hash of the entry before it and the hash of its own content. A changed, removed, inserted or reordered entry breaks the chain, and the verification names the first line that is not in order.
- **A key.** Without a key the hashes show accidents and careless edits; whoever can rewrite the whole file can also rewrite its hashes. With a key of the host the hashes can only be calculated by someone who has the key.
- **The end of the log.** A chain cannot show that entries were cut off at its end. The writer reports the hash of its last entry; a host that keeps this value somewhere else can show later that the log is complete.
- **Before, not after.** The start of every model call and of every tool call is an event of the execution log, so it is recorded before the call happens. When the log cannot be written, the run stops and no further call is started.
- **A missing entry ends the run.** What a step did is recorded after it, so the disk can refuse the entry of a step that was taken, such as a command. Whoever takes the step often answers for what goes wrong in it: a tool returns a failed result, and a completion criterion is not met. So the log keeps why it did not take the first entry that is missing, `IAuditLog.Failure`, and the audit trail of the run keeps the same for a log that does not. The monitor of the run looks there before every model call, tool call, command and approval and after every tool call, and the loop looks once more before it returns the outcome. The run ends as failed and names the entry, whatever it reached.
- **Bounded entries.** A long text, such as the arguments of a tool call, is shortened in the log. The log records that something happened and with what, not every character of it.
- **Outside the workspace.** A log file inside the workspace is rejected, because the tools of the agent could change it.

The form of an entry and the verification are described in the [monitoring guide](../monitoring/m12_production_readiness.md).

## Secrets

- **Which values.** The host names the secrets, or lets the configuration take the values of the environment variables whose names look like the names of secrets. A value with fewer than eight characters is ignored, because it occurs in ordinary text by chance.
- **Where they are removed.** From every tool result before the model receives it, from every message of the execution log, and from every text of the audit log. A longer secret is replaced before a shorter one that it contains.
- **Why at these places.** A secret that reaches the model is sent to the provider with the next request and can come back in any later answer. The logs are the other way out of the agent.
- **The key of a provider** can come back from its service, which may repeat the key that it refuses. The provider removes the key of its request from what the service says about a failure, before anything else in the agent sees it, also when the host names no secrets. The [guide of M1](m1_llm_integration.md#design) says why the provider does it.
- **The environment of commands** is the second half: a command that does not see a key cannot print it. See [Sandbox for commands](#sandbox-for-commands).

## Configuration

- **Sources.** Configuration files in the order that the host gives, the most general one first, and then environment variables. A file that does not exist is skipped, so a host can name the places where a file may be.
- **Merging.** A later source replaces single settings of an earlier one. A section is merged setting by setting. A list is replaced as a whole, so that a later file can take a rule away.
- **Environment variables.** A variable with the prefix of the agent sets one setting with a single value: a text, a number or, since M17, a truth value. The names of the sections and of the setting follow the prefix, separated by two underscores, in any case. Lists and named entries are set in a file. A variable with the prefix that names no setting is an error, not a setting that is silently ignored.
- **One check for everything.** Every file is checked against the form of the configuration by itself, then the settings in effect are checked for what they mean. Every problem is reported at once, each with its source and its setting.
- **Never from the workspace.** The agent looks for no configuration by itself; it reads the files that the host names. A file inside the workspace is rejected when the options for that workspace are created: it belongs to the repository, and the tools of the agent can write it, so either of them would decide what the agent may do.
- **Secrets are not settings.** The configuration names the environment variable that holds the key of the audit log, and the patterns for the names of secrets. It does not contain a secret, so the settings in effect can be shown.
- **What it produces.** The options of the agent loop, the permissions, the limits, the retries, the prices, the directory of the audit logs, the secrets, and the conditions of the sandbox for a workspace.

The settings are listed in the [operations guide](../operations/m12_production_readiness.md).

## Observability

| Event | When |
|-------|------|
| `PermissionDenied` | A tool call was refused by the permissions, or the user did not approve a call that was asked for before its tool ran |
| `ModelRetried` | A model call failed for a passing reason and is tried again; the message gives the attempt, the reason and the wait |
| `LimitReached` | The run used up a resource limit; the message names the limit and what was used |
| `UsageReported` | The report of the run in one line, before the end of the run |

With production options the messages of all events pass the removal of secrets before they reach the logger of the host.

Since D1 every event of a run with production options also carries what the run counted up to it, `AgentEvent.Counts`: a `RunCounts` with the model calls that were answered, the retries, the tool calls that ended and the tool calls that were denied. `RunMonitor` takes the numbers from the budget of the run, the same place from which the report takes them, so whoever shows a run while it works shows what the report says at its end. The events themselves cannot be counted for this: a composite call has the events of a tool call and does not count, and the model calls of a review count and have no events. An event that does not pass the monitor, such as one of the extensions or of the knowledge of the workspace, carries no counts.

## Composition

The host reads its configuration, creates the command runner and the audit log from it, and passes the production options to the factory of the runner:

```csharp
var configuration = AgentConfigurationLoader.Load([machineSettings, userSettings]);
var commandRunner = new ProcessCommandRunner(configuration.CreateSandboxOptions(workspaceRoot));

using var auditLog = new FileAuditLog(configuration.AuditDirectory!, key: configuration.GetAuditKey());

var runner = AgentRunnerFactory.CreateForCoding(
    languageModel, workspaceRoot, commandRunner, commandPolicy, approvalService, logger,
    configuration.Agent,
    extensions, knowledge,
    configuration.CreateProductionOptions(workspaceRoot, auditLog));

var result = await runner.RunAsync(new AgentTask("Add a farewell to the greeter."), cancellationToken);

Console.WriteLine(result.Report!.Describe());

var verification = await AuditLogVerifier.VerifyAsync(auditLog.FilePath, configuration.GetAuditKey(), cancellationToken);
```

A host that does not use configuration files creates the options itself:

```csharp
var production = new ProductionOptions(
    new PermissionOptions(
        PermissionMode.AcceptEdits,
        [
            PermissionRule.ForTool("run_tests", PermissionDecision.Allow),
            PermissionRule.ForAccess(ToolAccess.Write, PermissionDecision.Deny, "deploy/**")
        ]),
    new ResourceLimitOptions(maxDuration: TimeSpan.FromMinutes(30), maxCost: 2m),
    pricing: new PricingOptions(new Dictionary<string, ModelPrice> { ["gpt-4o*"] = new(2.5m, 10m) }),
    secrets: SecretRedactor.FromEnvironment(environment));
```

- The production options are an optional argument of both runner factories. The engineering runner of M11 gets them in the same way, and they cover the whole task, including the tests before its first change.
- With the options every part that the host passed is wrapped before the agent is assembled from it: the model by the retries and the budget, the command runner by the report of its commands, the approval service by the permissions, the tool executor by the permissions, the budget, the secrets and the limit on a result, and the logger by the secrets and the audit log. Nothing inside the agent holds an unwrapped part.
- The sandbox is not part of the production options. It is a property of the command runner, which the host creates, so that the commands of extensions and of the knowledge pass it as well.
- A runner has one budget. A new runner, for a new task or for the continuation of a task, starts from zero.

| A host uses | For |
|-------------|-----|
| `AgentConfigurationLoader`, `AgentConfiguration` | Reading the settings from files and from the environment, and creating the options from them |
| `ProductionOptions` | Passing permissions, limits, retries, prices, the audit log, the secrets and the instruments to a runner factory |
| `PermissionOptions`, `PermissionMode`, `PermissionRule`, `ToolAccess`, `PermissionDecision` | Saying what the agent may do |
| `SandboxOptions`, `SandboxLauncher`, `ProcessCommandRunner` | Starting the commands of the agent under the conditions of the sandbox |
| `ResourceLimitOptions`, `PricingOptions`, `ModelPrice`, `RetryOptions` | Limits, prices and retries |
| `AgentResult.Report`, `RunReport`, `ModelUsage`, `ToolUsage` | Reading what a run used |
| `AgentTelemetry` | Collecting the measurements with a listener or an exporter, by the name of the meter or by the meter itself |
| `FileAuditLog`, `AuditLogVerifier`, `AuditVerification` | Writing the audit log to a file and verifying it |
| `IAuditLog`, `AuditEntry` | Keeping the audit entries somewhere else |
| `SecretRedactor` | Naming the secrets that must not leave the agent |
| `ConfigurationException`, `ResourceLimitException` | The problems of a configuration, and the limit that stopped a call |

## Design decisions

- **Opt-in, in one argument.** Everything that needs a decision of the host is behind the production options. A host that passes none has the agent of M11, and the tests of the earlier milestones did not have to change.
- **Decide before the tool, not inside it.** The permissions stand in front of the tool executor. A tool cannot forget to ask them, and a tool of an extension is covered without knowing about them.
- **Deny wins.** With several rules, the order in which they were written must not matter for what is forbidden. An administrator who denies something can rely on it, whatever another file allows.
- **The tools keep asking.** A built-in tool describes its change better than its arguments do: the Git tool shows what a commit would contain. The permissions answer the question for the user when they can, and pass it on when they cannot.
- **The sandbox is honest about what it is.** Restricting the programs, the working directory and the environment is what a library can do on three operating systems without a helper. Real isolation needs the operating system, so the agent offers a launcher and does not pretend to be one.
- **Allow lists, not deny lists.** The programs and the environment variables are listed by what is allowed. A new program and a new secret are then excluded without anybody thinking of them.
- **Limits between steps.** Interrupting a model call or a command in the middle leaves a half-written file or an answer that was paid for and thrown away. Checking between steps keeps every step whole and overshoots a limit by one step at most.
- **Unknown is not zero.** A cost without a price and tokens without a report are named as what they are. A report that showed zero would be believed.
- **Metrics through the platform.** The metrics of .NET are part of the runtime, cost nothing without a listener, and are what the exporters of every monitoring system read. The agent takes no dependency on any of them.
- **The audit log is a file.** A file needs no service, can be copied and kept, and can be read without the agent. The chain of hashes is what makes a plain file a record.
- **Fail closed.** When the audit log cannot be written, the agent stops, and its run has not succeeded. An agent that went on would do things that nobody can examine later, and one that reported a success would hide that its log lacks a step.
- **Redaction by value.** Patterns that guess what a secret looks like miss some and hit ordinary text. The values that the host actually holds are known exactly.
- **Configuration is data outside the workspace.** A file format that can be checked as a whole gives an operator every mistake at once. Keeping it out of the workspace is what makes it trustworthy, so the options for a workspace are not created from a file inside of it.
- **The read-only mode completes without verification.** A mode in which the agent cannot build could otherwise never end a run. Nothing is weakened by it: a run with a change is verified as always.

## Limitations

- A command is not isolated by the operating system unless the host configures a launcher. Without one a build and a test run execute the code of the workspace with the rights of the user, and they can use the network. The launchers of the operations guide are examples that are not part of the tests.
- The list of programs names programs, not what they do. Git and the .NET SDK can themselves start other programs, for example through a build file or a setting of the repository. When the configuration of a repository includes a file of the working tree, the agent can write that file like any other; a rule for its path protects it.
- On Windows a symbolic link whose target does not exist is followed by its text, because the system names no place for it. When further links lie on its way, the text can name another place than the one at which Windows would create a file. Whoever puts such links into a repository reaches only a user who may create symbolic links and lets Git do so with `core.symlinks`.
- The memory and the processor time of a command are not limited. Its time and the output that is kept are.
- The limits are checked between steps. A run exceeds a limit by what its last step used, and the duration of a model call is bounded by the provider, not by the limit on the duration.
- The rules for reading cover the tools that read a file by its path and the search for text. They do not cover the indexes of the knowledge, the analysis of the repository, the output of Git and the output of commands.
- A rule compares the command line as text. A rule that allows a command by its beginning also allows what follows that beginning.
- A rule that protects a path from writing covers the file tools and, since D2, the files that `update_package` finds by itself. It does not cover what a tool of an extension writes, because nobody knows before the call which files that are. It does not cover what a command writes either: a command that a rule allows or that the user approves can change the file, which a run of M14 with a real model did with `git apply`.
- An approval request of an extension that the host started itself does not pass the permissions and reaches the user directly.
- Secrets are removed by their exact value. A secret that a tool returns in another form, for example encoded, is not recognized, and neither is a secret that the host does not know. The task that the user writes and the final answer of the model are not changed.
- An audit log without a key can be rewritten by whoever can rewrite the whole file, and a log that was cut off at its end is noticed only by a host that kept the hash of its last entry.
- The audit log records that a call happened, with its arguments shortened. It does not contain the content of files or the conversation with the model.
- Tokens are estimated when a provider reports none, and for a stream. The cost of a run is as exact as the prices that the host gave; the agent does not know what the provider charges.
- A model call that is tried again can be charged by the provider for an attempt whose answer was lost. Such tokens are not counted.
- There are no traces, only metrics and the two logs. A stream is not retried, and there is no second model to fall back to.
- Environment variables set single values. Rules, prices and lists are set in a file.
- The read-only mode is meant for the coding runner. An engineering task of M11 exists to change something and always needs a build, a test run and a review, so it cannot complete in this mode.
- Behavior with a real model was not validated in this milestone: all of its tests use a scripted model. M14 runs the agent with a real model that answers through the provider simulator.
