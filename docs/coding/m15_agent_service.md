# M15 — Agent Service: Coding

- [Back to index](index.md)

## Scope

M15 runs the agent as a service that a UI drives over a protocol. It adds a session host without a UI and without a network, the agent service on top of it, a client library, and a console client, and it moves the evaluation runner of M14 onto the session host. This guide describes how the code is built up and why. The protocol itself is described in the [protocol reference](../protocol/agent_service_v1.md), how the service is run in the [operations guide](../operations/m15_agent_service.md), and what the tests establish in the [testing guide](../testing/m15_agent_service.md).

## Projects

| Project | Kind | Refers to | Content |
|---|---|---|---|
| `src/MTPR.Agent.Hosting` | Library | Core, the five providers | The session host: sessions, runs, events, approvals, and the catalog of the providers |
| `src/MTPR.Agent.Client` | Library | nothing | The messages of the protocol, the handshake, the endpoint file, the files that one process holds at a time, and `AgentServiceClient` |
| `src/MTPR.Agent.Service` | Executable | Hosting, Client, ASP.NET Core | The agent service: Kestrel on the loopback address, the protocol, the access guard and the settings |
| `src/MTPR.Agent.Cli` | Executable | Client | The console client |
| `tools/MTPR.Agent.Evaluation` | Executable | Hosting, Service, Client | Runs a scenario in a session of the session host, or through the agent service |

The client library refers to nothing of the agent, so a client, such as the desktop application, does not carry the agent. The service refers to the shared framework of ASP.NET Core and to no package.

## The session host

`SessionHost` opens a `Session` on a workspace and keeps it until it is closed. A workspace has one session at a time; the comparison of the paths ignores case, as the file systems of Windows and macOS do. A session that is being closed keeps its workspace until its run has ended, because a stopped run ends only at its next step, which can be a build; a second session would change the same files meanwhile. A host that is disposed opens no session, and waits for the sessions that callers are closing as well.

- **Settings.** A session reads its settings through `ISessionSettings`: the configuration files and the environment variables. `SessionSettings` is a fixed list; the service passes its `SettingsStore`, whose files change when a client changes the settings, and which therefore reads them itself: `ISessionSettings.Read` waits for a change to end. A run reads the settings when it starts, so a change takes effect with the next run.
- **Assembly.** `AgentAssembly` turns the settings of M12 into the agent of a run: the configuration, the audit log with its key, the production options, and the coding or the engineering runner. It is the only place that assembles the agent; the evaluation runner of M14 assembled it by itself before.
- **Runs.** `Session.Start` assembles a `SessionRun` and lets it work apart from the caller. A session runs one task at a time. The end of a run is published together with the note that no run works any more, so whoever closes the session either waits for the run or finds its end among the events. A run that is stopped ends as cancelled at the next step of the agent. What the agent throws instead of returning a result, such as the continuation of a task without a checkpoint, ends the run as failed with the reason. The audit log is closed before the end is published, so whoever reads it after the end reads all of it.
- **Events.** `SessionEventLog` numbers the events of a session from 1, dates them with the clock of the host, and keeps them while the session is open. A reader starts after any number, gets what happened, and then every event as it happens. Closing a session completes the log after the end of its run: a reader gets the events that it has not read, and its reading ends. The events are `RunStartedEvent`, `AgentProgressEvent`, `ApprovalRequestedEvent`, `ApprovalAnsweredEvent`, `ApprovalExpiredEvent` and `RunEndedEvent`.
- **Approvals.** `ApprovalDesk` is the approval service of a run. A request becomes an event, and the run waits for the first answer, for the expiry, or for its stop. A decision and its event happen under one lock, so the events show one decision for a request and show it before what the run does next. An expiry counts as a denial. The desk writes `session.approval.answered` with the client, or `session.approval.expired`, to the audit log of the run; the agent writes its own entry for every answer, as in M12.
- **Failures.** `HostingException` says what cannot be done, and `HostingProblem` says whether the request was invalid, such as a workspace that does not exist or settings that the agent refuses, or whether it conflicts with the state, such as a busy or closed session or a workspace that is open already. The service answers the first with `400` and the second with `409`.
- **Providers.** `ProviderCatalog` creates a provider from its name, its address and its key, and knows the default address of every provider. It moved from the evaluation runner to the session host, because the service creates the providers of its runs as well.

## The service

`ServiceHost.StartAsync` takes the data directory for itself, prepares it, creates the secret, starts Kestrel on `127.0.0.1` and the port of the options, writes the handshake, and leaves it in the endpoint file. The builder reads no configuration file and no environment variable, so nothing but the options decides where the service listens. `ServiceHost` and `ServiceOptions` are public: the service runs in a process of its own through `Program`, and an application can run it inside its own process, as the evaluation runner does.

- **Routing.** `RequestRouter` answers every request: the access guard first, then the command of the path, and every refusal as `{"error": ...}` with its status. A `ProtocolException` carries the status of a refusal of the protocol; a `HostingException` is answered by its problem.
- **Access.** `AccessGuard` lets a request pass only from the loopback address, under the host name `127.0.0.1` or `localhost`, without the `Origin` of another site, and with the secret in `Authorization`. The secret is compared in constant time.
- **Mapping.** `ProtocolMapper` turns the session host into the messages of the protocol. A message holds names and values, never a type of the agent, so the agent can change without a change of the protocol. The values of enumerations are written as camel-case names with `ServiceProtocol.NameOf`.
- **Events.** The events of a session go out as Server-Sent Events, with the number as `id` and the type as `event`. A client names the last event that it has with `Last-Event-ID` or `?after=`, and the larger counts. The stream ends when the log of the session is complete, and a client that goes away cancels the reading. An event of the agent carries what its run counted so far, as `counts`, so a client that shows a run does not count the events by itself.
- **Settings.** `SettingsStore` is the `ISessionSettings` of every session of the service: `defaults.json`, the files of the start, and `settings.json` with the changes of the clients. A change is written to a file beside it and loaded with the files before it; the agent refuses it with a `ConfigurationException`, and then the change is removed, or it accepts it, and then the file replaces the changes. `Change` replaces what the clients changed before, and `Update` changes single settings in it with `ConfigurationPatch`. Reading and changing take turns under one lock, because Windows does not replace a file that somebody reads, and because `Update` reads the changes before it keeps the new ones: what another client changed in between would be lost otherwise.
- **One service for a data directory.** Two services with one directory would each overwrite the settings and the provider that the clients of the other one chose. So a service holds the file `service.lock` in the directory, with `FileLock`, from its start until it stopped. A second service waits for it up to `ServiceOptions.DirectoryTimeout`, 20 seconds, because the first one can be stopping just then, and otherwise fails with a `ServiceException` that names the directory. A start that fails, for instance on a port that is in use, gives the file back.
- **Stopping.** `DisposeAsync` removes the endpoint file first, when it still holds the handshake of this start, so that no client finds a service that is about to end. Then it closes the sessions, so their runs end as cancelled and the clients that follow their events get that end, stops Kestrel, which cuts off a client that reads no more after five seconds, and gives the data directory back last.
- **Command line.** `ServiceCommandLine` reads the options, starts the service, writes the handshake as the first line, and waits until a client asks the service to stop or the process is asked to stop. `StopSignal` turns Ctrl+C and the termination signal into a cancellation and keeps the process running until the service stopped. `ServiceEnvironment` holds what the service takes from its process, so a test gives it an environment of its own.

## The client library

- `ServiceProtocol` holds the version, the header of the client, the media type of the events, and the form of the JSON: web defaults, camel-case names of values, and nullable annotations and required constructor parameters that are respected, so a message without a value that it needs cannot be read on either side. The settings are the exception to these web defaults: `SettingsConverter` reads them as a configuration file is read, where the case of the letters of a name counts. The web defaults ignore it, and an object that is read with them cannot hold two names that differ in nothing else, such as two spellings of a model among the prices. A name that comes twice in a section cannot be read, as in a file.
- The messages are records, such as `SessionInfo`, `RunInfo`, `ResultInfo`, `UsageInfo` and `ServiceEvent`. `ServiceEvent` has the four fields of every event and leaves out the fields of the other types when it is written.
- `ServiceHandshake` reads and writes the handshake, and refuses one of another version or without a secret. `EndpointFile` writes it into a file that it makes private before the secret is written, reads it without keeping a service from writing or removing it, and removes it only when it holds the handshake of the service that stops. A file that cannot be removed does not make the stop fail.
- `FileLock` is a file that one process holds open at a time. The system frees it when that process ends, however it ended, so nobody waits for a process that was killed. A service holds one in its data directory, and `EndpointFile.TakeTurnAsync` gives the clients turns with one next to the endpoint file, so that two clients that start a service when none runs do not start two.
- `AgentServiceClient` sends every command with the secret and the name of the client, and throws `AgentServiceException` with the status and the message of a refusal, or without a status when the service cannot be reached or the client was closed before the answer came. A request that its caller cancelled ends with `OperationCanceledException`, as usual. `FollowAsync` parses the events with `SseParser` of .NET, connects again after a connection broke with the number of the last event, tries `ReconnectAttempts` times in a row with `ReconnectDelay` between them, and ends when the session is gone.

## The console client

- `CliCommandLine` reads a command and its options, finds the service through the endpoint file, and runs the command. A workspace takes the session that is open on it, or a new one.
- `RunFollower` follows one run: it reads the events, the answers of the user and Ctrl+C at the same time, because a console cannot be read without waiting and the events go on meanwhile. A run asks for one approval at a time, so the follower asks about one request at a time. A line belongs to the request that was asked when its reading started: when another client decided that request, the line answers nothing, also when the next request came meanwhile, and the user is told so and asked about the next request again. An approval is never given to a request that the user did not answer. When it ends, it cancels a read of the events that still waits before it puts the events away.
- `EventPrinter` writes the events as lines and leaves out the steps of every model call and every tool call, which the lines after them say as well, and events of types that it does not know.

## The evaluation runner

`ScenarioRunner` prepares the workspace and the settings, and opens an `IScenarioSession`: a `HostSession` in this process, or with `--through-service` a `ServiceSession`, which starts an agent service for the run with the settings of the run and drives it through the protocol, as any client does. Both start the runs, follow their events into the execution log, answer the requests for approval as the scenario says, and stop a run that the user stops. The service tells the usage of a run in numbers, and `ServiceSession.ResultOf` turns it into the result of the agent that the result of the run counts.

The settings of a continuation lie in `continuation.json`, which is listed from the start and written only before the task is continued; until then it does not exist and no run reads it. So the settings of a run are one fixed list, which a session of this process and a service read alike: `shared.json`, `scenario.json`, `command.json` with the file of `--settings`, such as the prices and the cost limit of a run against a service, `host.json` with the model and the audit directory, and `continuation.json`. The key of the audit log is the one of the settings after the last run.

## Design decisions

- **A session host below the service.** The service is a transport: what a session does is decided once, in a layer that tests and the evaluation runner use directly, and the protocol only carries it.
- **HTTP with JSON, and Server-Sent Events.** Both are part of .NET, a browser speaks both, and a client that connects again names the last event that it saw, as the standard provides. A pipe for the desktop application can follow when it is needed.
- **The loopback address and a secret per start.** The service changes files and starts commands, so it is a way into the machine. The host name and the origin are checked as well, because a page in a browser can reach the loopback address.
- **The handshake on the standard output and in a private file.** The client that started the service reads the first line; a second client reads the file. The file is removed only by the service that wrote it.
- **One service at a time for a data directory.** The settings and the provider in the directory belong to all clients of the user. The service enforces the rule itself, because whoever starts a second service need not know of the first.
- **One approval desk per run, the first answer decides.** Several clients can follow a session, and the audit log records which one answered. A request that nobody answers counts as denied after ten minutes, a setting of the service, so a run does not wait for ever for a client that is gone.
- **Events that end with their session.** A client that follows a session gets the end of its run, also when the session is closed or the service stops, and a client that connects again learns from `404` that the session is gone.
- **Keys in environment variables.** A client never holds a key, the protocol only says whether one is set, and the agent removes the value from what it sends and records. Since D1 a client can pass on a key that its user entered, which the service holds in its memory and treats in the same way; the [implementation details of D1](d1_desktop_shell.md#the-provider-of-the-runs) describe it.
- **Settings as configuration files.** The changes of the clients are one more file of M12, checked by the same loader, so the service has no second form of settings.

## Limitations

- One user on one machine; no access over a network.
- Sessions and their events live in the memory of the service and end with it.
- Version 1 serves no page; a UI in the browser needs the service to serve it under its own origin.
- The keys lie in environment variables, and since D1 in the memory of the service as well, until the secure store of the operating system is used.
