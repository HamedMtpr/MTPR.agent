# D1 — Desktop Shell and Live Run: Testing

- [Back to index](index.md)

## Scope

The scenarios below describe what the tests of this milestone establish. They are written at four levels:

- **Rule scenarios** check one rule on a value that the test supplies: the words for a status, the outcome of a run, an event that the view of a run shows.
- **Protocol scenarios** start the real service inside the test process, on the loopback address and a free port, and send it the new commands with the client library.
- **Presentation scenarios** run the view models against that service, with a scripted model, as the user interface runs them: on one thread, to which everything that the test waits for comes back, so a view model is read between two of its changes and never during one.
- **Window scenarios** open the window of the application on the headless platform of Avalonia, which needs no display. The application starts the agent service as a process of its own, as it does on the desktop of a user, and the provider simulator of M13 stands in for the provider. The tests click with the mouse and read what the window shows.

No scenario needs a key, a model or a network beyond the local machine. How to run the tests and measure coverage is described in the [testing index](index.md).

## The service

- **The provider choice.** The service lists the providers of the agent, with the address of each and whether it asks for a key. A choice takes effect for the runs that start from then on: a run calls the chosen address with the chosen key. An address is taken with or without the slash at its end, and a key without the spaces and the line break around it. The key appears in no answer and in no file of the data directory.
- **What outlives the service.** The provider and the address of a choice are read again by a service that starts without a provider; a key that a client sent is not. The name of a variable is kept, its key is read again at the next start, and a variable that holds no key any more leaves the provider without a key while the service still names the variable.
- **The start counts first.** A service that is started with a provider, or with a key, calls what its options say, in place of what a client chose before, and the choice of the client is not lost by it. A choice that cannot be read, because it is damaged, empty, or names a provider or an address that cannot be used, counts as no choice, and the next choice replaces it. Options that name a provider that the agent does not have fail the start.
- **Keys of several providers.** A choice without a key leaves the key of its provider as it is, the key of one provider is not the key of another one, the service still holds the key of a provider that the user comes back to, and an empty key removes it.
- **What is refused.** A provider that is not known, an address that is no address on HTTP or HTTPS, a key together with a variable, a variable that is not set, too short or not named as a secret, a key that is too short, and a key with a space or with a character outside ASCII are refused with their reason, and the choice before stays.
- **Secrets.** A key that a client sent is removed from what a run sends to the model and from what it records: a file of the workspace that holds the key reaches the model without it, and no file of the data directory holds it.
- **The check.** One request with a limit of 16 tokens goes to the model of the settings, with the provider, the address and the key that a run would use. The check says that the model answered, explains a refused key and a missing key, an unknown address or model and another refusal, says that the service of the provider cannot be reached, that its answer cannot be used, and that the address does not answer as the provider does, gives up after its time, and sends nothing when the settings cannot be used. A key that the service of the provider repeats does not appear in what the check found.
- **The process of the client.** A service that was told the process of its client stops when that process ends without asking it to stop, and stops at once when the process is gone already. A value that is no identifier of a process is refused.
- **The service as a process.** A client starts the service as a library and as a program, reads its handshake, gives it variables, and stops it. A service that could not start is reported with the first line of what it wrote, shortened when it is long; a program that cannot be started, that writes no handshake or writes nothing in time is reported and ended; a start that is cancelled ends the program; a service that does not stop in time is ended; and a service whose process ended already is left without a failure.

## The presentation

- **The connector.** Without a running service the application starts one of its own and stops it when it is done. A service that left its handshake is used and left running, also by a second application. A file that is damaged, that a service left behind, that names a program that does not know the secret, or that names a program that listens and does not answer, leads to no service. A user who gives up ends the connecting. Without a program of the service the connector says where it looked. The program is found next to the application, as a program of the system before a library, and the program that the environment names counts before both. A running service is looked for where the service of the application leaves its own handshake, and nowhere when it leaves none. The service is told the process of the application.
- **The shell.** It connects to a service that the application started and to one that ran already, says which, and stops only the first. It says why no service could be started and connects again when the user asks. Settings that cannot be used are shown first, and the settings are read again whenever the user opens them. A folder is opened as a workspace, by its written path or from the dialog; a path that is not full and a folder that does not exist are refused with their reason. The folder that is open already is the same session; another folder closes the session that the application opened and leaves a session of another client alone; a session that another client closed needs no closing. Before the application closes it asks only when a run would be lost: a run in its own service. A service that ended is reported as a lost connection, and the folder is opened again after the application connected again; a service that the application stopped itself is no loss. A service that does not answer is reported as lost.
- **A run.** The view shows live what a run does: its lines in their order, the counts of the model calls and the tool calls, and at the end the status, the answer, the usage and the cost. The next run starts with a display of its own. A stopped run ends as cancelled. What the service refuses is shown where the user asked, without counting the connection as lost. A run that another client started is shown and can be stopped. A session that another client closes is left, and events that cannot be followed are reported as a lost connection. Requests that do not reach the service say so and change nothing.
- **Approvals.** A request waits for the user with what the run wants to do and how long it waits. Approving lets the run go on, and denying stops the call and is counted. An answer to a request that another client decided a moment ago is no failure. A request that the service does not know is refused with its reason and stays on the screen. Requests leave the screen when they are answered, when they expire, and when their run ended.
- **The lines.** Denials, retries, warnings and failed runs are marked. The steps that the start and the end of a run say better are left out. A long text is shortened, a text of several lines is put on one, the display keeps its newest lines within its limit, and an event of a type that a later version of the protocol added is left out.
- **The settings.** They show the provider, the address, the model and whether a key is set. Saving sends them to the service: a key that the user entered counts before a variable and is cleared afterwards, a variable is named in place of a key, a model that the user did not name is left as it is, and the other changes of the settings are kept. What the service refuses is shown and changes nothing. The test saves first, says what the model answered or why it did not, and sends nothing when the settings could not be saved. Settings without a model say why no run can start, until the user names one. Another provider sets the address and the key fields back, and a list that shows no choice for a moment changes nothing.

## The window

- **Without a service** the window says why it has none and offers to connect again; nothing can be opened, and there are no settings to show.
- **A task that a responder answers.** The application starts its service, shows the settings first because no model is named, takes the address of the simulator, a model and a key from the user, and tests the connection, which the responder answers. The user opens the folder of a repository and starts a task. The agent asks before it reads each of two files, the user approves both in the window, and the run ends with the answer of the script. The window shows the counts, every line, the status, the answer, the usage and that the cost is not known. The task, its repository and the answers are those of the scenario `answer-question` of the evaluation.
- **A recorded run that needs no model.** The simulator replays the run of that scenario from the first validation round of M14, as a model answered it then. The options of the application name the simulator as a local server. The run ends as the reference of the replays says: succeeded after 3 iterations and 3 calls of the model.
- **A file that the agent writes, a stop, and a window that closes.** Without a word about permissions the agent asks before it writes a file, and writes it once the user approves. The user closes the window while the run works, is asked, and says no: the window stays and the run goes on. The user stops the run, which ends as cancelled. The user starts another run, closes the window and says yes: the application stops its service and closes.

## Pictures of the window

With the environment variable `MTPR_DESKTOP_PICTURES` set to a directory, the tests of the window draw it as on a display and save pictures of it there, one for every step, and a picture named `failed-...` of the window of a test that failed:

```bash
MTPR_DESKTOP_PICTURES=artifacts/desktop-pictures dotnet test tests/MTPR.Agent.Desktop.Tests
```

The pictures of the [operations guide](../operations/d1_desktop_shell.md) were taken this way. Without the variable the headless platform draws nothing, which is how CI runs the tests. It then measures text with a stand-in font that is larger than a real one, so the settings do not fit into the window there: a test scrolls a button into sight before it clicks it, as a user does, and a click that would land on something else fails the test at once.

## What the tests do not establish

- The window was not opened on a real display of macOS and Linux. The headless platform runs the same views, bindings and code on the three systems, without their window systems.
- The folder dialog of the system is not opened by a test. The shell is tested with a folder that a test names.
- No test calls a model. How the agent works with a live model was established in M14.
- The appearance is not compared with a reference. The pictures are for a person to look at.
