# D1 — Desktop Shell and Live Run: Operations

- [Back to index](index.md)

## Scope

This guide is for whoever uses the desktop application: how it is started, what it does with the agent service, how a repository is opened, how the provider, its key, the model and its price are set and tested, and how the application is used without a model, with the provider simulator. How the user talks with the agent, follows its work and approves its changes is described in the [guide of D2](d2_agent_chat_ui.md). How the application is built is described in the [building guide](../building/d1_desktop_shell.md), how its code is built up in the [implementation details](../coding/d1_desktop_shell.md), and what its tests establish in the [testing guide](../testing/d1_desktop_shell.md).

## The pieces

| Program | What it does |
|---|---|
| `MTPR.Agent.Desktop` | The desktop application: a window on the agent service. It contains no agent |
| `MTPR.Agent.Service` | The agent service of M15, which runs the agent. It lies in the directory `service` next to the application |
| `MTPR.Agent.Cli` | The console client of M15, which works with the same service |

## Starting the application

From the repository, `dotnet run --project src/MTPR.Agent.Desktop`, or `MTPR.Agent.Desktop` from the output of a build or of `dotnet publish`.

The line at the bottom of the window says what the application knows about its service:

| The line says | Meaning |
|---|---|
| Connecting to the agent service... | The application looks for a service, or starts one |
| Connected to the agent service that the application started. | No service ran, so the application started its own. It stops that service when it closes |
| Connected to an agent service that was running already. | A service of the user ran, and the application uses it. It leaves that service running when it closes |
| The connection to the agent service is lost. ... | The service ended or cannot be reached. **Connect again** stays with a service that still answers, so its runs go on, and otherwise looks for a service again. It asks before it stops a service of the application that does not answer. It opens the folder again that was open, and settings that are open keep what you changed there |
| Leaving the agent service... | The window closes. The application stops the service that it started, or leaves the one that ran already |
| Another sentence, in red | Why no service could be found or started; see [Troubleshooting](#troubleshooting) |

### The service of the application

- **A running service is used.** A service leaves its handshake in its endpoint file, `endpoint.json` in `MTPR.Agent/Service` of the application data of the user, and the application looks there first. The console client finds the same service, so `MTPR.Agent.Cli status` and `MTPR.Agent.Cli attach` work with the service of an open application, and a second window of the application works with the service of the first. Windows that are started at the same moment take turns: the first one starts the service, and the others wait for it and use it.
- **Otherwise the application starts one**, from the directory `service` next to itself. The service keeps its data where a service of the user keeps it, so the settings, the chosen provider and the audit logs are the same whether the application or the user started the service.
- **The service stops with the application.** When the window closes, the application asks the service that it started to stop. The service closes all its sessions, also those of a second window or of the console client, and a run that works ends as cancelled. An application that is ended from outside leaves no service behind either: the service watches the process of the application.
- **Runs that would be lost are asked for.** Before the application stops its service, it asks the service what works there. When runs work, it names each of them with its number, its client and its folder, whoever started them, and closes only after a yes. After the yes it asks the service once more. When a run works by then that no question named, the user is asked again, also when that run took the place of one that ended meanwhile. When the service does not answer within five seconds, the application asks too, because it cannot know what works there. A run in a service that ran already goes on without the application, and nothing is asked.
- **Connecting again asks as well.** A service that does not answer can still work, for instance on a machine that was busy or asleep, and **Connect again** has to stop the service of the application before it starts another one. So it asks first. A no stops nothing, and **Connect again** can be pressed later, when the service may answer again. After a yes the application stays with a service that answers by then. A service that ran already is left without a question, because it is not stopped.
- **A service that outlives the window** is one that the user starts himself, as the [operations guide of the service](m15_agent_service.md#starting-the-service) describes. Every window and the console client use it, and no window stops it. It is the better choice when several clients work at the same time.
- **One service works with a data directory at a time.** A second service that is started with the same directory waits up to 20 seconds, in case the first one is just stopping, and then does not start.

![The question before the application stops a service in which a run works](.media/d1_closing.png)

### The options of the application

The options of the application are the options of the service that it starts; they are described in the [operations guide of the service](m15_agent_service.md#starting-the-service). An application that attaches to a running service starts none, and its options are not used.

| Example | What it does |
|---|---|
| `MTPR.Agent.Desktop --data ~/mtpr-desktop --endpoint-file none` | A service of its own with data of its own. With `--endpoint-file none` the application looks for no running service and leaves no handshake; without `--data` it would not start while another service works with the usual data directory |
| `MTPR.Agent.Desktop --settings ~/mtpr/agent.json` | The service reads a configuration file of M12, for instance for the permissions and the limits |
| `MTPR.Agent.Desktop --provider local --address http://127.0.0.1:11434/v1/` | The service calls this provider at every start, whatever was chosen in the application before |
| `MTPR.Agent.Desktop --key-variable GAPGPT_API_KEY` | The service reads the key from this environment variable |

| Environment variable | Meaning |
|---|---|
| `MTPR_DESKTOP_SERVICE` | The program of the agent service, or its library `MTPR.Agent.Service.dll`, in place of the one next to the application |
| `MTPR_AGENT_*` | Single settings of the agent, as in M12. The service inherits the environment of the application |

A variable that holds a key must be set where the application is started, because the service reads it from its own environment.

## Opening a repository

Write the full path of the folder into the field **Repository** and press **Open**, or press **Browse...** and choose the folder. The service opens the folder as a workspace, and the runs work in it.

- A workspace has one session in a service. A folder that another client has open already, such as the console client, is followed and not opened again, with everything that was said and done in it. This holds for every path that leads to the folder, also through a link, and the window then shows the path with which the folder was opened first.
- When a run works in the folder already, the window shows it at once, also while it still reads what happened there before. You can stop the run. A message can be sent, and another folder can be opened, when it has ended.
- Opening another folder leaves the session of the folder before open, so its conversation is there again when that folder is opened again. Only a session that nobody used is closed: no client started a run in it, and nobody chose a permission mode or limits for it. A run that another client starts in the folder at that moment goes on. No other folder is opened while a run works in the folder that the window shows.
- A folder can take a while to open, for instance on a network drive that is slow to answer. When you choose another one meanwhile, the window shows the one that you chose last. When a run starts meanwhile in the folder that the window shows, also while you look for another one with **Browse...**, the window stays there and says that the other folder was not opened. Open it when the run has ended: its path is still in the field.
- A session in a service that goes on after the application stays open. `MTPR.Agent.Cli close <session>` closes it.

## The settings

**Settings** shows them, and hides them again. What you changed and did not save goes when they are hidden. The service keeps the settings, so they are the same for the console client. When no run can start with them, most often because no model is named, the application shows them first and says why.

![The settings, after a test of the connection](.media/d1_settings.png)

| Field | Meaning |
|---|---|
| Provider | `gapgpt`, `openai`, `openai-compatible`, `local`, `anthropic` or `google`. Another provider sets the address back to its own and empties the two key fields. The provider that the runs call gets back the address and the variable that the service has for it |
| Address | The address of the service of the provider, of a local server such as Ollama, or of the provider simulator |
| Model | The name of the model, as the provider names it. An empty field leaves the model as it is |
| Key | A key to set or to replace. It is sent to the service once and never shown again; the line below says whether a key is set, and for a provider that is chosen and not saved yet the service says it after the settings are saved. The service holds it in its memory until it stops and writes it nowhere, so it is entered again after the service was started again |
| Environment variable with the key | The name of a variable of the service that holds the key, in place of a key. The service keeps the name and reads the variable at every start. The value has at least 8 characters, and the name contains a word such as `KEY`, `TOKEN` or `SECRET` |
| Price of the model | What a million tokens of the input and of the output cost, in the currency of the settings, which is US dollars unless they name another one. With it the application shows what a run cost, and a limit of the cost can be set. The price belongs to the model that is named, so every model has its own. Two empty fields remove it |

- **Save** sends what you changed to the service. The runs that start from then on use it; a run that works keeps what it started with. A key that is entered counts before a variable. With both fields empty the key stays what it is.
- **What you did not change is not sent.** Another client can change the settings while the window shows them, and what it changed stays. After the saving the window shows what the service has, and says so when the provider, its address or the model was changed elsewhere. The provider and its address are one setting, and so are the two prices of a model. When two clients change the same setting, the last change counts.
- **The form waits for the service.** While the settings are read or saved, or a key is removed, the fields and the buttons take nothing, and **Settings** does not hide them. The answer of the service replaces what the form shows, so what you wrote in this moment would be lost with it, and what the service refuses is read here. The form is free again as soon as the answer is there. While a model takes its time to answer a test, you can go on writing.
- **What the service did not take stays in the form**, so you can correct it, or save it again after a lost connection. After **Connect again** the settings are still open: they show what you changed, and beside it what the service has now, and say so.
- **A saving can end with only a part of it saved.** The window sends the provider with its address and its key first, and then the model with its prices. When the service takes the first part and refuses the second one, the window names what is saved and what is not. What is saved counts for the next run already, which then works with the new provider and the model of before. Correct what the reason names and press **Save** again: only what is missing is sent. Nothing is taken back by itself.
- **When the answer of the service does not come**, nobody knows whether it has the change, and the window says so. Press **Connect again** and leave the settings open. The window then compares what you wrote with what the service has, and keeps only what is still missing there. A key stays in any case, because the service does not say which one it has. Save it again: a key that the service has already changes nothing.
- **When the settings are saved and could not be read afterwards**, the window says it, and nothing has to be saved again. Open the settings again, or press **Connect again** when the connection is lost, to see what the service has.
- **Save and test** saves, and then sends one short request to the model and says what came back: that the model answered, that the key was refused or is missing, that the address or the model is not known, that the service of the provider cannot be reached, or that no answer came in 30 seconds. Nothing is sent to the model when the saving did not come to its end, or when the settings could not be read after it. A provider that charges for its answers charges for this one as well. What came back counts for the settings that were tested: it disappears as soon as one of them changes, and a test during which they change shows no result and says why. A key that another client put in the place of the tested one is such a change, although the line below the key reads as before. The price is no part of the connection and changes nothing about it.
- **Remove key** makes the service forget the key of the provider, and the name of its variable. It changes nothing else, and what is not saved yet stays, also a key or a variable that you entered for the place of the removed one. When the answer does not come, the service can have removed the key all the same, and the window says so. The line below the key names what the service has after you connected again or opened the settings again.

The way to approve and the limits of a session are chosen below the field for the message, as the [guide of D2](d2_agent_chat_ui.md#approving-changes) describes. The other settings of M12, such as the rules of the permissions, are set in a configuration file that the option `--settings` names, or with `MTPR.Agent.Cli settings --change <file>`, and the window keeps them when it saves.

## Working with the agent

Write a message into the field at the bottom and press **Enter**. The agent answers it with a run, which the window shows step by step, and it asks before it changes a file or runs a command. **Stop** ends the run as cancelled at the next step of the agent. The [guide of D2](d2_agent_chat_ui.md) describes the messages, the steps, the approvals, the way to approve and the limits.

- **The counts** stand at the bottom while a run works: the iteration of the loop of the agent, the calls of the model and of tools, the calls that the permissions or the user did not let through, and the calls of the model that were tried again. They are the counts of the agent, so the last ones are those of the usage in the outcome. A call counts when it ended. The calls of the model that review a change count, and `verify_change` counts with its steps and not with its own call. The words before the counts say what the run does at this moment.
- **A run reads the settings when it starts.** What is changed while it works counts from the next message on.

## Working without a model

The provider simulator of M13 stands in for the provider, so the application runs without a key and without a model. Its guide is the [operations guide of the simulator](m13_provider_simulator.md).

### With a responder

A responder writes the answers of the model: a person, an assistant, or a program.

1. Start the simulator:

   ```bash
   dotnet run --project tools/MTPR.Agent.ProviderSimulator --configuration Release -- serve
   ```

2. In the application, open **Settings** and enter the provider `gapgpt`, the address `http://127.0.0.1:8113/gapgpt/v1/`, any name as the model, and any text of at least 8 characters without spaces as the key. With the provider `local` and the address `http://127.0.0.1:8113/local/v1/` no key is needed. Press **Save**.
3. Open a folder, write a message and press **Enter**. The run waits for the responder, who reads the request with `next` and answers it with `answer`, until the run ended.

A call of a run waits for its answer as long as the option `--timeout` of the service says, ten minutes by default. **Save and test** sends a request as well, which the responder answers with any text; the test waits 30 seconds for it.

### With a recorded run

A recording answers a run again as a model answered it once, so the application shows a whole run without anybody answering. This example replays the run of the scenario `answer-question` from the first validation round of M14.

1. Start the simulator with the recording:

   ```bash
   dotnet run --project tools/MTPR.Agent.ProviderSimulator --configuration Release -- serve --replay evaluation/validation/blind-1/recordings/answer-question.json
   ```

2. Write the settings of the recorded run into a file outside of every repository, such as `~/mtpr/replay.json`. The run was recorded with the tool calls in the text form and changed nothing:

   ```json
   { "model": "recorded", "toolCalls": "text", "maxIterations": 40, "permissions": { "mode": "readOnly", "rules": [] } }
   ```

3. Start the application with a service of its own that calls the simulator:

   ```bash
   dotnet run --project src/MTPR.Agent.Desktop -- --data ~/mtpr/replay-data --endpoint-file none --settings ~/mtpr/replay.json --provider local --address http://127.0.0.1:8113/local/v1/
   ```

4. Open a copy of `evaluation/scenarios/answer-question/workspace`, and send the task of `evaluation/scenarios/answer-question/scenario.json` as a message. The run ends as succeeded after 3 iterations, with the answer of the recording.

- **No test of the connection before a recorded run.** The simulator gives every request the next recorded answer, also the request of **Save and test**, and the run would then get its answers one too late.
- **A recording answers one run.** Start the simulator again to play it again.
- **The form of the tool calls** is the one of the recording: `text` for the recordings of M14, and `native` for a recording whose requests offered tools.

## Limitations

- The application sends messages. Engineering tasks, workflows and the history of the sessions belong to D3.
- A key that is entered in the application is held in the memory of the service and is entered again after a restart. The secure store of the operating system is a later step.
- Saving the settings is no transaction. The provider with its key and the model with its prices are saved one after the other, so a saving can end between the two, and a run that starts then works with the new provider and the model of before. The window says what is saved, and takes nothing back.
- The window sets the way to approve and the limits of a session. The rules of the permissions, and what holds for every session, are set in a configuration file or with the console client.
- An application that is ended from outside asks nobody. The service that it started stops, and the runs in it end as cancelled, also those of other clients. So does a run that another client starts in the moment between the last answer of the service and its stop.
- There is no installer. The application runs from the output of a build or of `dotnet publish`.
- The window was tested on the headless platform on Windows, macOS and Linux, and opened on a real display on Windows only.

## Troubleshooting

| The application says | What to do |
|---|---|
| No agent service runs, and the program of the agent service was not found in '...'. | Build the solution, which puts the service into `service/` next to the application, or name the program in `MTPR_DESKTOP_SERVICE` |
| The agent service ended with the exit code 2 before its handshake. ... | An option of the application is not an option of the service; the sentence names it |
| The agent service ended with the exit code 1 before its handshake. ... | The service could not start. The sentence says why: its port is in use, another service works with its data directory, or its data directory or its endpoint file cannot be used |
| ... Another agent service works with the data directory '...'. | Use that service, by starting the application without `--endpoint-file` or with the endpoint file of that service, stop it, or give the application a data directory of its own with `--data` |
| Another application still looks for the agent service, or starts it. | Another window has been starting its service for a minute. Press **Connect again**, or close the other window |
| The application cannot look for a running agent service. ... | The endpoint file, or the file with `.lock` after its name next to it, cannot be read or written. The sentence names the reason |
| The configuration of the agent is not valid. ... The setting 'model' is missing. | Name the model in the settings and save |
| The service of the provider refused the key. / asks for a key | Enter the key, or the name of the variable that holds it, and save |
| The service saved ... It did not save ... Correct the problem and save again. | What is not saved is still in the form. Correct what the reason above names, and save again. What is saved counts for the next run already |
| The service may have saved ... Connect again to see what it has. | The connection was lost before the answer came. Press **Connect again** and leave the settings open. What the service does not have stays in the form, to be saved again |
| The service may have saved ... Save again, or open the settings again to see what it has. | The service failed while it saved. Open the settings again, which show what the service has, or save again: a change that it has already stays as it is |
| The agent service cannot write '...'. ... | The service has what it had before. The sentence names the reason: the disk is full, for example, or another program holds the file. Repair the cause and save again |
| The agent service cannot read '...'. ... | The file with the changes of the settings is damaged, or another program holds it, and no run starts until it can be read. Repair the file, or replace all changes with `MTPR.Agent.Cli settings --change <file>`, and press **Connect again** or open the settings again |
| The settings are saved, but their current values could not be read from the service. | Nothing has to be saved again. Open the settings again, or press **Connect again** when the connection is lost |
| ... The service may have removed the key all the same. ... | Press **Connect again** or open the settings again. The line below the key says whether the service has one |
| The connection to the agent service is lost. | Press **Connect again**. A run of a service that ended is lost; a run of a service that goes on is shown again. What you changed in open settings and did not save is still there |
| Connecting the application again stops its agent service, ... | The service of the application does not answer. Say no, wait a moment and press **Connect again** to keep the runs in it, or say yes to stop it and to start another one |
| A run works in '...' now, so '...' was not opened. Open it when the run has ended. | Wait for the end of the run, or stop it, and press **Open**. The path is still in the field |
| '...' is no full path of a folder. | Write the whole path of the folder, from its root |
