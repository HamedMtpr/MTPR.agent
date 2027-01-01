# M12 — Production Readiness: Testing

- [Back to index](index.md)

## Scope

The scenarios below describe what the tests of this milestone establish. They are written at four levels:

- **Rule scenarios** check one rule on a tool call, a budget, a log or a configuration that the test supplies, with a clock that the test sets. Rules about files run on a temporary directory, with links where a rule is about links. On Windows the share that the system keeps for each drive stands for a directory of the network. Only an administrator may open it, and the tests that need it are skipped for another user.
- **Integration scenarios** start real commands under the conditions of the sandbox, and send requests to a model provider that the test answers.
- **Composition scenarios** run the agent as it is assembled in production with the production options. The model and the commands are scripted.
- **End-to-end scenarios** run the agent the way a host runs it for real: the configuration is read from files and from the environment, the commands start in the sandbox, and the audit log is a file. The compiler, the test runner and Git are real. Only the model is scripted.

How to run the tests and measure coverage is described in the [testing index](index.md).

## Workspace confinement

- A path through a link that leads out of the workspace is rejected, also when the link itself is named, and the message says that a link leads outside.
- A link that stays inside the workspace is accepted, and the path is returned as it was named.
- The paths of a workspace that is itself reached through a link are accepted.
- A directory next to the workspace whose name differs from it only in the case of a letter is outside where the file system keeps both: the directory, a file in it and its full path are rejected. The workspace in another case is the workspace exactly where the file system finds it by this name. A separator at the end of the root, the root of a drive and the case of a drive letter or of the name of a share change nothing.
- A workspace on a share is confined like every other one: a link that stays inside is accepted, and one that leads out is rejected.
- A link to a file outside the workspace is rejected, whether its target exists or not.
- The links of a path are replaced by their targets one after the other, also a link to a file and a link whose target does not exist. A link on a share leads to a place on this share.
- A link that steps back behind another link leads to the file that the system reads, on Linux and macOS, directly and through a chain of links. When this file lies outside the workspace the path is rejected, although the text of the link stays inside.
- Links that lead in a circle end with an error, also when the path grows on the way. 63 links are followed, and no more.
- A link whose place has no other name counts as a drive of its own: a directory that holds the link does not hold what lies behind it, and the place behind the link holds what lies there.
- A path that names a stream is rejected on Windows, for a file and for a directory, and names a file of its own on other systems. A path with a null character is rejected everywhere, and the message shows the character.
- The search for text does not follow a link to a directory, neither one that leads out of the workspace nor one that stays inside, and it does not read a link to a file. What a link names inside the workspace is found once, at its own place. A search that is told to start at a link names the files behind it by their own place, and asks for them by this name whether it may read them.
- The walk over the files of the repository lists neither a linked directory nor a linked file.
- The search skips the files that it is told not to read, and it asks for every file once.
- Files in the root of a workspace that look like the inside of a repository are not used as one, and the program that their configuration names is not started; a command that names the directory as its repository starts it. `git status` and `git diff` run no hook that lies in the working tree, and a command that changes the repository runs it.

## Access and subjects

- Every built-in tool has its kind of access. A tool of an extension that says that it changes files writes; any other tool that is not built in is a tool of an extension.
- The Git operations that only read are told from the ones that change. A Git call without a readable operation counts as a change.
- Only the built-in calls that change or execute ask the user by themselves.
- The subject of a file tool is its path relative to the workspace root, written in one form whatever the separators are. The subject of a build, a test run and the verification of a change is the path of the target, in which a backslash separates two names on every system. A move has both of its paths. A path with a link on its way has the place behind the link as a second subject. A path outside the workspace stays absolute, and it is the only subject, wherever a link on its way leads. When the links lead in a circle, the path is compared as it is named.
- A path that cannot be a path names no file. The subject of a command is its command line, and the subject of Git is its operation. Other calls have no subject.

## Patterns

- A pattern for paths matches segment by segment: a star stays inside a segment, a question mark stands for one character of it, and two stars span any number of segments, at the beginning, in the middle and at the end.
- A pattern is read as a path: with either separator, with a leading current directory and with a trailing separator.
- A pattern for text lets a star stand for any characters, also across lines. Characters that mean something in other pattern languages are ordinary characters.
- Letters are compared without case.
- A pattern with many stars is answered at once on a long text that almost matches it.

## Permission rules and modes

- Without a rule the mode decides by the access of the call, for every combination of mode and access.
- A rule for a tool decides the calls of that tool, by name and by a pattern for names. A rule for a kind of access decides every call with that access, whichever tool makes it.
- Of several rules that describe a call the most restrictive one decides, in whatever order they are written.
- A rule overrides the mode in both directions: it allows in the read-only mode and denies in the autonomous mode.
- A move is allowed only when a rule allows both of its paths, and it is restricted when a rule restricts one of them.
- A rule without a pattern applies to every call of its tools. A rule with a pattern does not apply to a call without a subject.
- A file tool that writes below the data of the repository is denied whatever the rules say, also as the destination of a move, through a link, and by a name with characters without a width. Reading there, the Git tool and files with similar names are left to the rules, also a Persian name with such a character.
- A rule that denies a directory holds for a build, a test run and the verification of a project in it whose target is written with backslashes and with a detour through another directory, on every system.
- A rule that restricts a directory holds for a call that reaches it through a link, and a rule that allows a directory does not allow a link in it that leads out of what the rule describes.
- A rule for a path that asks or denies holds for every file that a call is about to change, also when the call does not name it, such as the file that holds the version of a package, and for the place that a file moves from. The most restrictive rule about one of these files decides. A rule that allows, a rule for another tool or another access and a rule without a pattern take no part in this.
- An approval request that belongs to no tool call is decided by its name. A request under a name that is not known is asked for in the default modes, denied in the read-only mode and approved in the autonomous mode, although a tool call with that name would run.
- Arguments that are not what a tool expects do not make the decision fail, and neither does a path that is longer than the system allows.
- Reading a file follows the rules for reading.
- The options keep the mode and the rules in their order, use the default mode without rules, and reject a mode that is not known and a missing rule. A rule describes itself in a few words, and two rules that say the same are equal.

## Permissions around a tool call

- A call that is allowed runs without the user. A call that is denied does not run, and the model is told which rule or mode decided and not to repeat the call.
- A call that does not ask by itself is asked for before it runs, with its name and its arguments. When the user denies it, it does not run.
- A built-in tool that changes something asks by itself with its own description, and the user is asked once.
- The request of a call that is allowed is answered without the user. A call that the user approved before it ran is not asked for again when it asks itself.
- A request of another action during a call is decided by its own name, also when the call itself is allowed.
- A rule about a file that the call is about to change decides when it restricts more than what was decided about the call, and also about a request that belongs to no call. When it denies, the user is not asked, and the model, the execution log and the audit log get the rule and the file. When it asks, the user answers, and a denial is reported as one of the user.
- What was decided about a call is known only inside that call: not after it, and not in a call that runs at the same time.
- Every answer is recorded with who gave it: the user or the permissions.

## Sandbox for commands

- The options use the default programs, variables, time and output limit, keep what is given, and reject a blank workspace, a blank program or variable, a time that is not positive or too long, and an output limit below one.
- A program is compared with the list without case. A directory is accepted when it is the workspace root or lies below it. A variable is compared with the list without case, and a name in the list can end with a star.
- A program that is not on the list is not started, and neither is a command that starts outside the workspace. An allowed program runs below the workspace.
- A command sees a listed variable of the agent and a variable with a fixed value, and it does not see a variable that is not listed. The variables that keep a command from being profiled win over what the host sets.
- Without sandbox options a command inherits every variable, and it is still told not to ask for input.
- A command whose output exceeds the limit returns its beginning, a note and its end.
- A command that exceeds the time of the sandbox is stopped.
- A command that reads its input finds it closed and ends, instead of waiting until its time limit.
- With a launcher the command is started through it, and the launcher is given the workspace root and the working directory.
- Bounded output keeps everything within its limit and without a limit. Beyond the limit it keeps the beginning and the end with the number of removed characters, down to a limit of one character and of none, and it never keeps half of a character pair.

## Resource limits and usage

- A budget that was not used reports nothing. A budget adds up the model calls with their tokens and their price per model, the tool calls with their failures and their longest call per tool, the commands and the retries.
- The cost of a run is not known when a model without a price was called.
- A model call is refused when the model calls, the tokens or the cost are used up, and a tool call when the tool calls are. The message names the limit and what was used, and an amount of money is written without the zeros of its calculation.
- The time counts from the first call of the runner, and both kinds of call are refused when it is used up.
- The options have no limit by default, keep what is given, and reject a limit that is not positive.
- The price of a model is found under its identifier, whatever its case, and otherwise under the longest identifier with a star that describes it. Tokens are priced by the million. A negative price and a blank currency are rejected.
- Without a report of the provider one token is counted for every four characters, rounded up.
- The report describes itself in one line with the calls, the tokens, the cost and the durations. It says when tokens were estimated and when the cost is not known.

## Metering model calls

- A model call is recorded with the usage that the provider reports. Without a report the usage is estimated and marked as such.
- A call is refused before it reaches the provider when a limit is used up.
- A failed call is recorded with its duration, and the failure is passed on. A cancelled run records nothing.
- A stream passes its chunks on, and its usage is estimated from the text. A stream is refused as well when a limit is used up.

## Retries

- A response with a status for a timeout, for too many requests, for an overload or for a server error can pass. A call without a usable response can pass as well: a call that was not sent, that did not finish in time, whose connection broke or whose answer could not be read.
- A request that the provider rejects will happen again, and so will a failure that has nothing to do with the provider.
- A call that succeeds at once is not repeated.
- A call that fails for a passing reason is tried again with a wait that doubles, up to the longest wait and up to the number of attempts. When every attempt fails, the last failure is passed on.
- A failure that will happen again is passed on at once.
- The wait that a provider asks for is used. A provider that asks for more patience than the host has is not asked again.
- A call that never finished in time is reported as a failed call, not as a cancelled run. The cancellation of the run is passed on without another attempt, also during a wait.
- The wait really passes before the next attempt, on a clock that the test moves.
- A stream is passed on without a retry.
- The options use the default attempts and waits, reject values that are not usable, and calculate no wait when none is configured.
- A failed response becomes a failure with the name of the provider and the status. The wait is read as seconds and as a date, and a date that has passed asks for no wait.
- A provider of the shared OpenAI protocol, the Anthropic provider and the Google provider each report the wait of a response that says that the provider is busy.

## Audit log

- A log creates its directory and a file of its own. It writes one line per entry, with the number of the entry, the hash of the entry before it and the hash of its own content, and every entry is on the disk when the call returns.
- Entries that are written at the same time form one chain.
- A write to a closed log fails and leaves the chain where it was. A log that records nothing accepts every entry.
- An entry that the disk refuses fails for its caller with the kind of the entry and the reason, and nothing writes it later: neither the next entry, nor the closing of the log, which succeeds also while the disk still refuses it. The log remembers why the first missing entry is missing, also when it takes every later one. When a failed write left the beginning of its entry, the next entry takes the place of it, and when none follows, the closing of the log removes it. The log is in order after each of these. An entry is refused in the tests on Windows, where another program can hold a part of a file, and the beginning of one is left in those on the other systems. On every system an entry with a number that JSON does not know is refused.
- A log without an entry leaves no file when it is closed. Closing it does not fail while another program reads the file, and closing it twice does nothing more.
- A log is verified as it was written, also while it is still being written, and an empty log is in order.
- The verification names the first line that is not in order: a changed entry, a removed entry, an entry of another log with the right number, a line that is no entry, a line whose end was replaced, an entry that was cut off, and an entry with a fitting hash that the log did not write.
- A log that was written with a key is verified only with that key, and an entry that was rewritten without the key is noticed.
- An entry gets the time and the identifier of its runner, and secrets are removed from its texts.

## Secrets

- Every occurrence of every secret is replaced. A secret that contains another one is replaced as a whole, and case matters.
- A value that is too short to be a secret is ignored, and without secrets nothing changes.
- The secrets of an environment are the values of the variables whose names look like the names of secrets, by the default patterns or by the given ones.

## Monitoring a run

- Every event passes without secrets to the logger of the host and to the audit log. A long message is shortened in the audit log and kept in the execution log.
- A model call, a failed model call, a retry, a tool call, an approval, a command and the end of a run are each counted, written to the audit log and published as measurements. A model without a price is recorded without a cost.
- The measurements are published under the name of the agent: runs by status with their duration, model calls with their tokens, their cost and their duration, failures and retries, tool calls with their duration and the decision about them, and commands with their duration. Without a price no cost is published, and released instruments publish nothing.
- A command is reported with its exit code and its duration. A command that was not allowed to start is reported without an exit code.
- After an entry that the log did not take, no model is asked, no tool runs, no command starts, nothing is approved and nobody is asked for it, and a composite call takes no further step. It makes no difference whether the log takes the later entries, whether it remembers its failures itself, and whether the run or its host wrote the entry. The end of the run is still written.
- Every runner has an identifier of its own.

## Configuration

- With only the model set, every other setting has its default.
- Every setting is read: the options of the loop, the permissions with their rules, the sandbox with its programs, variables, time, output limit and launcher, the limits, the retries, the prices, the directory and the key of the audit log, and the patterns for secrets.
- Additional variables are added to the default ones.
- A later file replaces single settings of an earlier one: a section is merged setting by setting, and a list is replaced as a whole. A file that does not exist is skipped.
- Environment variables replace single settings, whatever the case of their names. The configuration works without any file when the environment names the model, and it reads the environment of the process when none is given.
- The settings in effect can be shown, and the key of the audit log is handed out as a copy.
- Settings that limit the cost of a model without a price can be read, and say why no run starts with them. With the price of the model, or without the limit, they say nothing.
- The production options combine the settings with the audit log, the instruments and the clock that the host gives.
- A configuration file inside the workspace is rejected when the sandbox or the production options for that workspace are created, and accepted for another workspace. A missing workspace is rejected.
- A missing model is reported with the way to set it.
- A file that is not JSON, that sets a setting twice, that contains an unknown setting, a value of the wrong type or a value that is not allowed, or that is not an object, is reported with its path and its setting. A file that cannot be opened or may not be read is reported as well.
- An environment variable that names no setting with a single value is reported: an unknown name, a section, a list, a named entry and a name below a setting. A value that does not fit the type of its setting is reported with the setting.
- A value that cannot be used is reported with its section: a blank text, a number out of range, a rule without or with both of its targets, a time or a limit that is not positive, waits in the wrong order, a negative price, and a key variable that is not set or empty.
- Every problem of every source is reported at once.

## The agent loop

- A model call that does not finish in time, and an answer that cannot be read, end the run as failed with the reason.
- A run that is cancelled during a model call ends as cancelled.
- A refused model call and a refused tool call end the run as stopped by a limit, with an event that names the limit.
- An unexpected error inside the loop ends the run as failed, and the outcome is still saved and remembered.
- A run whose audit log lacks an entry ends as failed, also when the entry goes missing after the answer or while the outcome is stored.
- A tool call that is cancelled by something other than the run fails the run and is not taken for a cancellation.
- With a monitor the outcome carries the report, and the report is logged before the end of the run.
- A tool passes on that a limit of the run is used up, instead of reporting a failed call.
- A limit that is used up during the tests before the first change ends an engineering task as stopped by the limit and saves its state.

## Composition scenarios

- **A run reports what it used and audits every step.** The outcome carries the model calls, the tokens, the cost and the tools; the execution log ends with the report and the end of the run; and the audit log holds the steps of the run in their order under one runner.
- **A rule that denies keeps a file from being written**, the model is told which rule, and the user is not asked. The same holds for an upgrade that names nothing but the package, when the rule describes the file that holds the version. A rule that asks brings such an upgrade to the user, although the mode allows it.
- **The mode decides whether a change asks the user**: once in the default mode, never in the modes that accept it, and never in the read-only mode, where nothing is written.
- **An agent that only reads completes with its answer** when it changed nothing. A change that a rule allowed to it is verified as always.
- **Nothing is written below the data of the repository**, also when everything is allowed, and also when the call has another name for the directory: a link that leads there and, on Windows, its short name, the name of one of its streams or its name with a dot at the end.
- **A search returns only what may be read**, and reading the denied file is refused.
- **A tool of an extension that changes files is asked for before it runs**, and a tool of an extension that changes nothing is not.
- **A run ends as stopped by a limit** when its model calls or its tool calls are used up, with the report of what it used.
- **A tool result stays within its limit**, with its beginning and its end.
- **A model call that fails for a passing reason is tried again**, and a failure that will happen again ends the run at once.
- **The secrets that the host knows reach neither the model nor the logs.**
- **A run that cannot be audited does not go on.** With a log that cannot be written the model is not called, and a tool whose start cannot be recorded does not run. When a command, an approval, a model call or an entry of the host cannot be recorded, the run ends as failed and names the entry, although the tool answers the failure as one of its own and the log takes every later entry; a change whose approval cannot be recorded is not made. A command that cannot be recorded in the tests before the first change keeps an engineering task from starting. A message whose last command cannot be recorded ends as failed as well, and the next message still knows its answer.
- **The commands of a run are reported**, and a Git call that only reads counts as reading.
- **A cost limit needs a price for the model**, and an audit log inside the workspace is rejected.
- **An engineering task is watched from the tests before its first change**: they are approved, counted and audited as a tool call of the task.

## End-to-end scenarios

The scenarios carry the `EndToEnd` category together with the end-to-end scenarios of the earlier milestones.

**A coding task runs under the configuration of the host and leaves a record that can be verified.**

- The settings of the machine and of the user lie in two files outside the workspace, and an environment variable replaces one more setting. The host creates the sandbox, a keyed audit log and the production options from them.
- The provider is overloaded at the first call, and the call is tried again.
- A file of the workspace holds the key of the provider. The model reads the file and gets it without the key.
- The model adds a feature with its test in the mode that accepts edits, so nobody is asked. A write that a rule denies does not happen, and the model is told which rule. A command that no rule describes is left to the user, who is asked once.
- The real build and the real tests run in the sandbox. One test of the project passes only when it sees the variable that the host configured for commands and does not see the key of the provider, which the agent itself has in its environment.
- After the review the task completes. The outcome carries the model calls including the retry and the reviewer, the tokens, the cost at the configured price, every tool with its calls and failures, and the commands.
- The audit log is verified with the key of the host up to the entry that the host saw last, and not without the key. It names the decision and the result of every tool call, who answered every approval, and the test command with its exit code. It does not contain the key of the provider. A copy with one changed entry is not accepted.
- The measurements of the run are published: the run, the retry, the model calls with their tokens and their cost, the tool calls, the commands and the denied decision.

**An agent that only reads looks at the repository and changes nothing.**

- In the read-only mode the history of the real repository is read and the files are searched.
- Writing a file, staging it, building and running a command are each refused with the mode that decided, and the user is never asked.
- The run completes with its answer, and Git reports no change afterwards.
- The audit log, which is written without a key here, is verified and names the access and the decision of every call.

**An engineering task stops at its budget and is continued by a host that raises it.**

- The cost of a run is limited. The tests of the project run in the sandbox before the first change, as a tool call of the task.
- The model finds what is not tested and writes a test. Its next model call would exceed the limit, so the run ends as stopped by the limit with what it cost.
- The checkpoint holds the outcome, the notes, the changed file and the test run.
- The host raises the limit with an environment variable and continues the task with a new runner, whose budget starts from zero. Its instructions say how the earlier run ended.
- After a real build, a real test run with one more test and a review, the task completes.
- Each start of the host wrote an audit log of its own, and both are verified.

**The agent stays inside the workspace, even when its permissions allow everything.**

- A directory of the workspace is a link to a directory of another project.
- In the autonomous mode, reading through the link, reading with a path that climbs out of the workspace, listing the link and writing through it are each refused. Nothing is created in the other project, and its content reaches the model in no message.
- The search finds only the file of the workspace.
- A program that the command policy of the host allows, and that the sandbox does not list, is not started.
- The audit log shows that the permissions allowed every one of these calls: what stopped them holds without any rule.

## Coverage

- Line coverage: 100%
- Branch coverage: 100%

The coverage gate in CI fails below these values.
