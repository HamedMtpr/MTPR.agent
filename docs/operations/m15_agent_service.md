# M15 — Agent Service: Operations

- [Back to index](index.md)

## Scope

This guide is for whoever runs the agent service and uses the console client: how the service is started, where it keeps its data, how a key reaches it, how it is stopped, and how a task is run, followed, answered and found again from the command line. Whoever writes a client finds the protocol in the [protocol reference](../protocol/agent_service_v1.md). How the service is built and tested is described in the [building guide](../building/m15_agent_service.md) and the [testing guide](../testing/m15_agent_service.md).

## The pieces

| Program | What it does |
|---|---|
| `MTPR.Agent.Service` | Runs the agent as a service on the local machine. It holds the sessions, the settings and the key of the provider, and its runs work in the workspaces of the machine. |
| `MTPR.Agent.Cli` | The console client: it starts a task in a workspace, shows the run live, answers its requests for approval, and finds a run again. |

The service runs apart from its clients. A run goes on when the console client is closed, and the console client, or any other client, follows it again. Several clients can follow one session at a time.

## Starting the service

From the output of a build, or with `dotnet run --project src/MTPR.Agent.Service --`:

```bash
dotnet MTPR.Agent.Service.dll --settings ~/mtpr/agent.json --provider gapgpt --key-variable GAPGPT_API_KEY
```

The first line of the output is the handshake, one line of JSON with the version of the protocol, the address and the secret:

```json
{"protocol":1,"address":"http://127.0.0.1:51234/","secret":"q9W2h0yXxP6iCq1J4m2dX9-4hHqX0p8vXo3w0kz7r_U"}
```

The service runs until a client asks it to stop or until the process is asked to stop with Ctrl+C or a termination signal. Then it removes its endpoint file, so no client finds it any more, and closes its sessions, so a run that works ends as cancelled and its audit log is complete.

| Option | Meaning | Default |
|---|---|---|
| `--port <port>` | The port on `127.0.0.1` | `0`, a free port that the system chooses |
| `--settings <file>` | A configuration file of M12; repeat it for several, the most general one first | none |
| `--data <directory>` | The data directory: the settings and the provider that clients choose, and the audit logs | `MTPR.Agent/Service` in the application data of the user |
| `--provider <name>` | `gapgpt`, `openai`, `openai-compatible`, `local`, `anthropic` or `google` | the provider that a client chose before, and `gapgpt` when none did |
| `--address <address>` | The address of the service of the provider, or of the provider simulator | the address of the provider |
| `--key-variable <variable>` | The environment variable that holds the key of the provider | no key |
| `--timeout <seconds>` | How long one call of the model may take | `600` |
| `--approval-timeout <seconds>` | How long a request for approval waits for an answer before it counts as denied; `none` waits until the run stops | `600` |
| `--endpoint-file <file>` | Where the handshake is left for a client that did not start the service; `none` leaves it nowhere | `endpoint.json` in `MTPR.Agent/Service` of the application data of the user |
| `--client-process <id>` | The process of the client that started the service. The service stops when that process ends, also when it ends without asking the service to stop | the service runs until it is asked to stop |
| `--help` | Shows the options | |

Relative paths start from the current directory. The exit code is `0` when the service ran and stopped, or was asked to stop before it started. It is `1` when the service could not start: its port is in use, its data directory or its endpoint file cannot be used, or another service works with its data directory. It is `2` when the options cannot be understood. The reason is written to the error output.

### The settings

The settings of the runs are the configuration files of M12. A run reads them when it starts, in this order:

1. `defaults.json` in the data directory, which the service writes at its start: it keeps the audit logs in `audit/` of the data directory.
2. The files of `--settings`, in their order.
3. `settings.json` in the data directory: the changes that clients made through the protocol, which outlive the service. `MTPR.Agent.Cli settings --change <file>` replaces them, and a file with `{}` removes them.

A later file replaces single settings of an earlier one, and the environment variables `MTPR_AGENT_*` replace single settings of all of them, as in M12. A configuration file that lies inside a workspace is refused, as in M12. A change that the agent would refuse is not kept. When the settings cannot be used, the service still starts: `MTPR.Agent.Cli status` says that there is no model, `MTPR.Agent.Cli settings` says why, and no run starts until they are fixed. It also says when a limit of the cost keeps every run from starting because the price of the model is missing.

### The provider

The three options `--provider`, `--address` and `--key-variable` say which provider the runs call. A service that is started with one of them calls what they say: without `--provider` that is `gapgpt`, and without `--address` the address of the provider itself. A service that is started without all three calls the provider that a client chose before, which lies in `provider.json` of the data directory, and `gapgpt` when no client chose one. A client, such as the desktop application, chooses another provider while the service runs, for the runs that start from then on; the choice is described in the [protocol reference](../protocol/agent_service_v1.md#provider-choice).

### The key

The key of the provider is never written to a file. It reaches the service in one of two ways:

- **An environment variable of the service**, named with `--key-variable` at the start, or by a client while the service runs. The variable must hold at least 8 characters, and its name must contain a word such as `KEY`, `TOKEN` or `SECRET`, so that the agent removes the value from what it sends to the model and from what it records; otherwise the service refuses to start, or refuses the choice of the client. The name of a variable that a client named is kept for the next start.
- **A key that a client sends**, as the desktop application does for a key that the user enters. The service holds it in its memory until it stops, and the agent keeps it out of what it sends to the model and out of what it records, as it does with the value of a variable. After a restart of the service the key is entered again.

The protocol says whether a key is set and never shows it. A provider that needs no key, such as a local server, runs without one. The secure store of the operating system follows in a later milestone.

### The endpoint file

The service leaves its handshake in an endpoint file, by default `endpoint.json` in `MTPR.Agent/Service` of the application data of the user: `%LOCALAPPDATA%\MTPR.Agent\Service` on Windows, `~/.local/share/MTPR.Agent/Service` on Linux and `~/Library/Application Support/MTPR.Agent/Service` on macOS. The console client finds the service through this file. On Linux and macOS only the owner can read it; on Windows it lies in the profile of the user. The file holds the secret, so it must not be copied to another user. The service removes it when it stops, unless a second service has written its own handshake into it meanwhile.

One service per user is the usual case. A second service needs its own `--endpoint-file` and `--data`, and its clients name the file with `--endpoint-file`. The service sees to the data directory itself: a second service with the same `--data` waits up to 20 seconds, in case the first one is just stopping, and then ends with the exit code `1` and the reason.

A client that starts a service when none runs, as the desktop application does, takes a turn first, so that two of them do not start two services at the same moment. The turn is the empty file `endpoint.json.lock` next to the endpoint file, which the client holds open meanwhile. The file stays and needs no care: the system frees it when its client ends, also when that client was killed.

### The data directory

| Path | Content |
|---|---|
| `defaults.json` | The defaults of the service, written at every start |
| `settings.json` | The changes of the clients. There is no file before the first change |
| `provider.json` | The provider that a client chose: its name, its address and the name of the variable that holds its key, never a key |
| `audit/` | The audit logs of the runs, unless the settings name another directory |
| `endpoint.json` | The handshake, when the endpoint file has its default place |
| `endpoint.json.lock` | The turn of the clients that look for a service and start one, next to the endpoint file. An empty file, which stays |
| `service.lock` | Held by the service that works with the directory. An empty file, which stays |

The audit log records which client started a run (`session.run.started`), with the place of a message in its conversation and the settings that the session has of its own, which client answered a request for approval (`session.approval.answered`), and that a request expired (`session.approval.expired`), besides what M12 records.

## Security

- The service listens on `127.0.0.1` only, so another machine cannot reach it. Access from another machine needs encryption and credentials and is not part of M15.
- Every request needs the secret of the current start of the service. A request from another origin, under another host name or from another address is refused, so a web page that the user visits cannot call the service.
- Whoever holds the secret is the user. The secret lies in the output of the service and in the endpoint file, which only the user can read.
- The service changes files and starts commands with the rights of its user, within the permissions and the sandbox of M12. The permissions decide what is asked; the client answers what is asked.

## The console client

`MTPR.Agent.Cli` finds the service through its endpoint file; `--endpoint-file <file>` names another one. It names itself `console` to the service, so the audit log records it.

```bash
dotnet MTPR.Agent.Cli.dll message "Add a test for an empty line to the parser."
```

```text
Session session-1 opened on '/home/dev/repo'.
Run run-1 started by console: message 1 of conversation 1: Add a test for an empty line to the parser.
   0 runStarted: Add a test for an empty line to the parser.
   1 toolCompleted: read_file (call-1-1): Succeeded
Approval run-1-approval-1 requested: edit_file: Apply 1 edit(s) to 'tests/Parser.Tests/ParserTests.cs'.
     modified tests/Parser.Tests/ParserTests.cs (+4 -0)
     @@ -12,4 +12,8 @@
          [Fact]
          public void Parse_Should_SplitALineAtItsSpaces() =>
              Parser.Parse("a b").Should().Equal("a", "b");
     +
     +    [Fact]
     +    public void Parse_Should_GiveNothing_When_TheLineIsEmpty() =>
     +        Parser.Parse(string.Empty).Should().BeEmpty();
      }
     Without an answer it counts as denied at 18:52:09.
Approve run-1-approval-1 (edit_file)? [y/N] y
Approval run-1-approval-1 approved by console.
   2 toolCompleted: edit_file (call-2-1): Succeeded
     modified tests/Parser.Tests/ParserTests.cs (+4 -0)
Approval run-1-approval-2 requested: run_tests: Run 'dotnet test --nologo /home/dev/repo/tests/Parser.Tests'.
     Without an answer it counts as denied at 18:52:31.
Approve run-1-approval-2 (run_tests)? [y/N] y
Approval run-1-approval-2 approved by console.
   4 toolCompleted: run_tests (call-4-1): Succeeded
   6 usageReported: 7 model call(s), 61234 + 1890 tokens, 0.0123 USD; 9 tool call(s), 2 command(s); 42.1 s in total, 30.5 s in the model, 9.8 s in tools.
   6 runCompleted: Succeeded: The parser has a test for an empty line.
Run run-1 ended: succeeded after 6 iteration(s).
The parser has a test for an empty line.
Changed files (1):
     tests/Parser.Tests/ParserTests.cs
Usage: 7 model call(s), 61234 + 1890 tokens, 0.0123 USD; 9 tool call(s), 2 command(s); 42.1 s.
```

A request shows the change that it is about, and a yes holds for exactly this change. What belongs to a line stands below it and further in, so nothing that a run writes can be taken for a line of the client, and a control character in it is shown as its number, such as `<U+001B>`.

| Command | What it does |
|---|---|
| `message <text>` | Sends a message to the conversation of the workspace, shows the run that answers it live, and answers its requests for approval. The next message goes on with what this one left, as the [guide of D2](d2_agent_chat_ui.md#what-the-agent-remembers) describes. The words of the message need no quotes. |
| `run <task>` | Starts a task that knows nothing of the runs before it, and shows its run in the same way. |
| `attach` | Follows the latest run of a session again, from its start, with what happened while no client followed it. It shows how the requests for approval were decided meanwhile, and asks only about one that still waits. |
| `sessions` | Shows the open sessions and their runs. |
| `close <session>` | Closes a session, whoever uses it; a run that works in it ends as cancelled, also when another client started it. |
| `settings` | Shows the settings of the runs; `--change <file>` replaces the changes with the settings of a file. With `--session <session>` both are about the permission mode and the limits that a session has of its own. |
| `status` | Shows the version, the provider, whether a key is set, the model, how long a request for approval waits, and the open sessions. |
| `stop` | Asks the service to stop. |

Options of `message`: `--conversation <current|new>` goes on with the messages before this one, which is the default, or starts a new conversation. `--workspace`, `--checkpoints`, `--documentation`, `--memory` and `--approve` are those of `run`.

Options of `run`:

| Option | Meaning |
|---|---|
| `--workspace <directory>` | The workspace; the current directory by default. A session that is open on it already takes the run, whatever path it was opened with. |
| `--kind <kind>` | Runs an engineering task of this kind: `general`, `feature`, `refactoring`, `bugFix`, `regressionFix`, `testGeneration`, `migration` or `dependencyUpgrade`. Without it, `--target` or `--id`, the task is a coding task. |
| `--target <project>` | The project or solution with which an engineering task is verified |
| `--id <identifier>` | The identifier of an engineering task |
| `--continue <identifier>` | Continues the engineering task with this identifier, in place of a new task |
| `--checkpoints <directory>` | The checkpoints of the engineering tasks, for a new session; an engineering task needs them |
| `--documentation <directory>` | Documentation of the workspace for a new session; repeat it for several |
| `--memory <file>` | The memory of the workspace for a new session |
| `--approve <ask\|yes\|no>` | Asks about every request for approval, the default, or approves or denies every one |

Options of `attach`: `--session <session>`, `--workspace <directory>` and `--approve`. Without `--session` it follows the session of the workspace, which is the current directory unless named; when no workspace is named and the current directory has no session, it follows the only open session.

- **The workspace.** Every path of a directory leads to its one session: with a separator at the end, with `..`, through a link, and in another case of its letters where the file system finds the directory by it. Where the file system tells the cases apart, as Linux usually does, `Shop` and `shop` are two workspaces, each with a session of its own.
- **Answers.** With `--approve ask` the client asks `[y/N]` and reads a line: `y` or `yes` approves, anything else denies. A line answers only the request that was asked when the user began it. When another client answers first, or nobody answers in time, the line that the user writes then is not used, also when the run asks the next request meanwhile: the client says so and asks about the next request again. When the input ends, the client says so, and every request is denied.
- **Ctrl+C** asks the service to stop the run that `message`, `run` or `attach` follows, and the client shows how the run ended. To leave a run working, close the console instead, and follow the run again later with `attach`.
- **Exit codes.** `0` when the command was done and its run succeeded, `1` when the command could not be done, such as when no service runs or the service refused it, `2` when it cannot be understood, and `3` when its run ended without success: failed, stopped or at a limit.

## Running the evaluation through the service

The evaluation runner of M14 runs a scenario through the agent service with `--through-service`: it starts a service for the run, with the settings of the run, opens a session on its workspace and drives it through the protocol as a client does. A recorded run has the same outcome through the service as without it:

```bash
dotnet tools/MTPR.Agent.Evaluation/bin/Release/net10.0/MTPR.Agent.Evaluation.dll run answer-question --replay evaluation/validation/blind-1/recordings --through-service
pwsh .github/scripts/replay-reference.ps1 -ThroughService
```

The workflow `Replay` replays the validation rounds through the service when it is started with the input `through service`. The data of the service of a run lies in `service/` of the directory of the run.

## The baseline with an API

At the end of M15 the scenarios of M14 ran with DeepSeek V4.1 Flash through the API of GapGPT, every scenario twice, through the agent service, under a cost limit of 0.25 USD for every run. All 18 runs passed, so every scenario has the rate 100%; they used 264 model calls and about 2.35 million tokens, as the service reported them, for 0.51 USD. The [baseline](../../evaluation/validation/api-baseline/README.md) holds the report, the results, the settings and the command.

The deployment that GapGPT hosts in Iran, `gapgpt/deepseek-v4.1-flash`, answered the text protocol of the agent with nothing: its server takes the calls that the model writes in its native form out of the answer when the request carries no tools. In the native form of M16 it passed 17 of 18 runs, as the [comparison](../../evaluation/validation/native-comparison/README.md) records; it needs `toolCalls: native`. A baseline runs against another model with the same command and its own prices in a file of `--settings`.

## Troubleshooting

| What the client says | What to do |
|---|---|
| `No agent service runs: the endpoint file '...' does not exist.` | Start the service, or name its endpoint file with `--endpoint-file`. |
| `The agent service cannot be reached.` | The service stopped without removing its endpoint file, for example when its process was killed. Start it again. |
| `The request needs the secret of the agent service.` | The endpoint file belongs to an earlier start of the service. Start the service again; it writes a new file. |
| `The workspace '...' is a link to '...', where no directory exists.` | The directory was moved or deleted, or its drive is not connected. Connect the drive, or let the link name the directory again. |
| `The workspace '...' cannot be opened. ...` | The message names the reason: the links of the path lead in a circle, for example, or the user may not follow one of them. |
| `The session 'session-1' keeps no checkpoints, so it cannot run an engineering task.` | The session of the workspace was opened without `--checkpoints`. Close it and run the engineering task with `--checkpoints`. |
| `The session 'session-1' runs 'run-1'. A session runs one task at a time.` | Wait for the run, follow it with `attach`, or stop it with Ctrl+C in `attach`. |
| `The endpoint file '...' of the agent service cannot be read.` | Another program holds the file, or it belongs to another user. The message names the reason. |
| `The agent service cannot write '...'. ...` | The settings and the provider are what they were before. The message names the reason: the disk is full, for example, or another program holds the file. Repair the cause and make the change again. |
| `The agent service cannot read '...'. ...` | The file with the changes of the clients is damaged, or another program holds it, and no run starts until it can be read. Repair the file, or replace all changes with `MTPR.Agent.Cli settings --change <file>`. |
| `The audit log cannot be opened in '...'.` | The service cannot write into this directory, and no run starts without its audit log. The message names the reason. Repair it, or name another directory in the setting `audit.directory`. |
| `Run run-1 ended: failed after ...`, and below it `The entry '...' could not be written to the audit log: ...` | The disk is full, for example, and the agent does nothing more once an entry is missing in its record. The step that the entry names can have been taken, so look at the workspace, as the [monitoring guide](../monitoring/m12_production_readiness.md#when-the-log-cannot-be-written) describes. Repair the cause and start the next run; the session goes on. |

| What the service says when it does not start | What to do |
|---|---|
| `The agent service cannot listen on the port 5000.` | Another program uses the port. Start the service without `--port`. |
| `Another agent service works with the data directory '...'.` | Use the service that runs, which `MTPR.Agent.Cli status` finds, or stop it. For a second service name a directory of its own with `--data`, and an endpoint file of its own with `--endpoint-file`. |
| `The data directory '...' of the agent service cannot be used.` | The directory or a file in it cannot be written. The message names the reason. |
| `The endpoint file '...' of the agent service cannot be written.` | Name another file with `--endpoint-file`, or `none` for a service that only the client that started it uses. |

## Limitations

- The service serves one user on one machine. Several users, a service that is hosted for others, and access over a network are not part of M15.
- The key of the provider lies in an environment variable; the secure store of the operating system follows later.
- The sessions and their events live in the memory of the service. When the service stops, its sessions are closed; an engineering task is continued in a new session from its checkpoint.
- A directory that is reached through two mounts counts as two workspaces, such as a drive letter for a directory of the network. So does a directory to which a link on a share of Windows leads outside of the share. The same holds when a link gets another target while a session is open through it, and the new target is then opened by its own path. Two sessions can change the same files in these cases, so open such a directory by one path.
- The events of a session are kept while it is open, so a session with very many runs holds all their events until it is closed.
- Version 1 serves no page, so a UI in the browser is not yet possible, and the desktop application of the next track is its first graphical client.
