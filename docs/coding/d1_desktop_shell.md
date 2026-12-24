# D1 — Desktop Shell and Live Run: Coding

- [Back to index](index.md)

## Scope

D1 is the first step of the desktop application track. It adds the desktop application, a client of the agent service of M15: it starts the service, opens the folder of a repository, sets the provider, its key and the model, runs a task, shows the run live, asks the user where the run asks, and shows how the run ended. The application contains no agent. This guide describes how the code is built up and why. How the application is used is described in the [operations guide](../operations/d1_desktop_shell.md), how it is built in the [building guide](../building/d1_desktop_shell.md), and what the tests establish in the [testing guide](../testing/d1_desktop_shell.md).

## Projects

| Project | Kind | Refers to | Content |
|---|---|---|---|
| `src/MTPR.Agent.Presentation` | Library | Client, CommunityToolkit.Mvvm | What the application shows and does, as view models without a user interface |
| `src/MTPR.Agent.Desktop` | Executable | Presentation, Avalonia | The views, the folder dialog, and the place where the application is put together |
| `src/MTPR.Agent.Client` | Library | nothing | New: `AgentServiceProcess`, `FileLock` with the turns of the clients, the counts of a run in its events, and the messages of the provider choice and of the check |
| `src/MTPR.Agent.Service` | Executable | Hosting, Client, ASP.NET Core | New: the provider choice, the check of the connection, the stop with the process of a client, and one service at a time for a data directory |
| `tests/MTPR.Agent.Presentation.Tests` | Tests | Presentation, Client, Service | The view models against a service inside the test process |
| `tests/MTPR.Agent.Desktop.Tests` | Tests | Desktop, Service, the provider simulator | The window on the headless platform, with a service in a process of its own |

The presentation refers to the client library and to nothing of the agent, and the desktop project refers to the presentation. The desktop project names the service project only so that the service is built first and copied next to the application; nothing of the service is linked into the application, and its output holds no assembly of the agent.

## The service that the application works with

`ServiceConnector` finds the service for the application.

- **A service that runs already is used.** The connector reads the endpoint file in which a running service left its handshake, and asks that service what it is. A service that answers is used as it is, and left running when the application closes. A file that holds no handshake, a file that a service left behind when it was ended, a program that answers without knowing the secret, and a program that listens and does not answer within five seconds all count as no service.
- **Otherwise the application starts one.** `ServiceConnector.Locate` finds the program: the one that the environment variable `MTPR_DESKTOP_SERVICE` names, or `MTPR.Agent.Service` in the directory `service` next to the application, as a program of the system or as a library that `dotnet` starts. The options of the application are the options of that service. `AgentServiceProcess` starts the program, reads the handshake from the first line of its output, and stops it: it asks the service to stop, which closes the sessions, waits fifteen seconds, and then ends the process with the processes that it started.
- **Applications take turns.** Two applications that start at the same moment would both find no service, and both would start one. So the connector takes a turn before it reads the endpoint file, with `EndpointFile.TakeTurnAsync`, and gives it back when the service that it started has left its handshake. The next application then reads that handshake and uses the same service. The turn is the file `<endpoint file>.lock`, which one process at a time holds open. The system frees it when that process ends, however it ended, so an application that was killed keeps nobody waiting. A connector waits up to 60 seconds for its turn, `TurnTimeout`, and then says that another application still looks for the service. An application that is started with `--endpoint-file none` looks for no running service and takes no turn.
- **One service works with a data directory.** The turns bind only those who take them. Whoever starts a second service in another way, from a console for instance, is stopped by the service itself: it holds the file `service.lock` in its data directory from its start until it stopped, waits up to 20 seconds for a service that is just stopping, and otherwise refuses to start. The [implementation details of the service](m15_agent_service.md#the-service) describe it. Two applications therefore never work on the settings and the sessions of a user with two services.
- **The service does not outlive the application.** The connector adds `--client-process` with the process of the application to the options. The service waits for the end of that process as it waits for a request to stop, so an application that is ended from outside leaves no service behind.
- **The names of the variables.** The variables of the application start with `MTPR_DESKTOP_`. A variable that starts with `MTPR_AGENT_` sets a setting of the agent, and the service, which inherits the environment of the application, would refuse an unknown one as a setting that cannot be used.

`ServiceConnection` is what the shell holds: the client, whether the application started the service, a task that completes when that service ended, and how to stop it. The shell knows `IServiceConnector` only, so the tests give it the services that they start.

## The provider of the runs

Until D1 the options of the service named the provider, and a key came from an environment variable alone. A user of a desktop application chooses a provider in a window, so the choice moved into the protocol, and the service still holds it: the application stores no setting and no key.

- **`ProviderStore`** holds the provider, its address and its key. A service that is started with `--provider`, `--address` or `--key-variable` calls what those options say. A service that is started without them reads `provider.json` in its data directory, the choice that a client made before, and calls GapGPT when there is none. A file that cannot be read counts as no choice. `Change` checks a choice before anything changes, writes it before it takes effect, and returns what the service says about itself.
- **Keys.** The store keeps one key for each provider, in memory. A choice that names no key leaves the key of its provider as it is, so a client that changes the address sends no key again, and the key of one provider is never sent to another one. `ProviderKey` refuses a key that the agent could not keep to itself: one with fewer than 8 characters, and one with a space, a line break or a character outside ASCII, which a header of a request does not take. A variable is checked as the option `--key-variable` is.
- **Secrets.** The agent removes the value of every environment variable whose name says that it is a secret from what it sends to the model and from what it records. A key that a client sent is no value of a variable, so `ProviderStore.Environment` adds it to the variables that the runs read, under the name `MTPR_SERVICE_KEY_<PROVIDER>`. `SettingsStore` reads its environment from the store for every run.
- **Connections.** A run keeps the HTTP client that it started with. The store keeps one client for each address until the service stops, so a choice that changes the address does not break a run that works.
- **`ConnectionCheck`** sends one request with a limit of 16 tokens to the model of the settings, with the provider that a run would use, and turns what comes back into a sentence for the user. It ends with a time limit of its own and not with the request of the client, so that an end before the limit always is an answer. What it found goes through `ProviderStore.Redact`, because a service of a provider can repeat the key that it refused.
- **`ProviderCatalog.NeedsKey`** says that a local server asks for no key, which a client shows next to the provider.

The three commands and their messages are described in the [protocol reference](../protocol/agent_service_v1.md#provider-choice). They are additions within version 1 of the protocol.

## The presentation

The view models are plain classes on `ObservableObject` of the MVVM toolkit, with the commands of the toolkit. The properties and the commands are written out; the source generators of the toolkit are not used, so the code that runs is the code that is read and measured.

- **`ShellViewModel`** connects, opens a folder, and holds the view of the run and the settings. Opening a folder asks the service for its sessions first: a workspace has one session in a service, so a session that is open on the folder is followed, also when another client opened it. A session that the application opened itself is closed when the user opens another folder; a session of another client is left alone. No other folder is opened while a run works.
- **Closing.** `ShellViewModel.CloseAsync` leaves the service when the window closes. A service that ran before the application goes on, and nothing is asked. A service that the application started stops, which ends the runs of all its sessions, and other clients can work in it as well. The application shows one session, so it does not know what is lost by itself: it asks the service for its sessions, and the question names every run that works in one of them, with its client and its workspace. After a yes the shell looks again. A run that started while the user read the question is asked about, and one that ended meanwhile is not. A run whose start is still on its way to the service counts as well. A service that does not answer within five seconds, `Patience`, is asked about in general, because the shell cannot know what is lost then. After the last yes the state is `Closing`: no command starts anything any more, a request that still waits for its answer ends without a failure, and a service that is found only now is left again.
- **Connecting again.** The connection counts as lost when the service ended, when a request did not arrive, or when the events broke off, and in the last two cases the service can still work. `ConnectAsync` therefore asks the service of the connection before first, and stays with it when it answers, so that the runs in it go on. Only a service that ended or does not answer is left, and then the connector looks for one. The folder that was open is opened again.
- **`RunViewModel`** follows the events of one session from its first event and turns each of them into what the view shows: a line of the live display, the counts, the requests for approval that wait, and the outcome. The events are the one source of what the run does. A command sends its request and changes nothing else, with one exception: a run counts as working from the click on Start until the service reports its start or refuses it, so that no second run is started in between. The display is that of the last run of the session; a new run clears it. It keeps at most 2000 lines.
- **Counts.** The view counts nothing by itself. The monitor of a run adds what it counted so far, `RunCounts`, to every event that passes it, the protocol carries it as `counts`, and the view shows it: the calls of the model, of tools, the denials and the retries. So the numbers of the live display are the ones that the run reports at its end. The events do not tell which calls count: a call of `verify_change` has events of its own beside those of its steps while only the steps count, and a call of the model for a review has no event and counts.
- **Approvals.** `ApprovalViewModel` is one request that waits. An answer that another client gave first, and a request that expired, are no failures of the user: the service answers `409`, and the events say what was decided. An answer that did not arrive leaves the request on the screen.
- **`SettingsViewModel`** reads the settings from the service and sends them back. A key that the user enters counts before a variable, is sent once and is cleared; the service says only whether it has one. The model is one of the settings of M12, so it is written into the changes of the clients without touching the other changes. Another provider sets the address and the key fields back, so that a key or a variable of one provider is not sent for another one. The test of the connection saves first, and then tests what a run would use.
- **What a test found** counts for the settings that it tested and for no others. As soon as one of them changes, because the user writes something else or because another client changed the service, the finding, its colour and the notice go. A change while the test still runs leaves it without a finding, and the notice says why. Settings that are saved or read again as they were keep the finding. The service says whether it has a key only about the provider that its runs call, so for a provider that is chosen and not saved yet the view says that the service will say it after the settings are saved.
- **`ServiceViewModel`** is the base of the two: it shows what the service refused where the user asked for it, and reports a request that did not reach the service to the shell, which shows the connection as lost and offers to connect again.
- **`RunOutcome`, `EventLine` and `Wording`** hold the words: the status of a run from its name in the protocol, the counts with one thing or several, and the time of the day of the user.
- **One thread.** The view models change what they show without locks. Everything that they wait for comes back to the thread that started it, which is the thread of the user interface in the application.

## The views

The views are XAML with compiled bindings, on the Fluent theme. They hold no decision: what is enabled, what is shown and what is said come from the view models. The code behind them does three things that only a window can do. `MainWindow` holds a closing window open until the application left the service, and shows the questions of the shell in a `ConfirmWindow`, whose text scrolls when it names many runs. `RunView` keeps the newest line of the live display in sight. `StorageFolderPicker` shows the folder dialog of the system. `App.CreateWindow` puts the window, the shell and the connector together.

## Coverage

The coverage gate requires 100% of every `MTPR.Agent.*` assembly that the tests load. The presentation is covered completely, by tests that need no window. The desktop assembly holds the views and is left out of the measurement, explicitly: by the attribute `ExcludeFromCodeCoverage` on the assembly, and by the filters of the workflow. Its views are checked by the tests on the headless platform, which open the window, click and read what it shows.

## Decisions

- **Avalonia 12.2 and CommunityToolkit.Mvvm 8.4**, both under the MIT license.
- **Two projects for the application**, so that everything that decides lies in an assembly that is measured.
- **The provider is chosen through the protocol and kept by the service.** The application stays a screen of the service, and the console client and a later UI in the browser see the same settings.
- **A key that the user enters lives in the memory of the service.** It is written nowhere and is entered again after a restart. The secure store of the operating system is a later step.
- **The check of the connection is a command of the service**, because only the service has the key.
- **What a stop of the service would end is asked of the service.** The application shows one session, and the service that it started can serve other clients as well.
- **A turn and a data directory are held with an open file.** The system frees such a file when its process ends. A file whose existence alone says that something is taken stays behind when its program is killed.
- **The agent counts, and the clients show its counts**, so that no client has to know which events count.
