# D2 — Agent Chat UI: Operations

- [Back to index](index.md)

## Scope

This guide is for whoever talks with the agent in the desktop application: how a message is sent and answered, what the agent remembers, what the window shows of its work, how changes are approved, how a session gets a permission mode and limits, and how a conversation runs without a model. How the application is started, which service it works with, and how the provider, its key and the model are set is described in the [guide of D1](d1_desktop_shell.md), and all of it holds in D2 as well. How the code is built up is described in the [implementation details](../coding/d2_agent_chat_ui.md), and what the tests establish in the [testing guide](../testing/d2_agent_chat_ui.md).

## Talking with the agent

Open the folder of a repository, write a message into the field at the bottom, and press **Enter**. **Shift+Enter** begins a new line, and **Send** does the same as Enter.

![The steps of a message, its changes as differences, and its answer](.media/d2_chat.png)

- **A question** ends with its answer. The window says **No file changed**, and nothing is built or tested for it.
- **A change** is a coding task: when the agent changed a file, its answer counts only after the build, the tests and the review of the change. What the answer does not say, the steps above it show.
- **The next message goes on** with what was said and done before, so `Now do the same for the other parser` works.
- **A message works with what was chosen before it**: the approval, the limits and the settings, also when it is sent right after the choice. It waits until the service has them. When the service refuses them, or its answer does not come, the message is not sent: it stays in its field, and the window says why.
- **New conversation** lets the next message start a conversation in which the agent knows nothing of the messages above. The messages of before stay in the window.
- **Stop** ends the run as cancelled at the next step of the agent. The files that it changed stay changed, and the next message tells the model that nobody verified them.
- One run works in a session at a time. The next message can be written while a run works. It stays in its field and is not sent by itself: send it when the run ended.

What happens in the session comes from the service, so the window shows also what another client does there: a message of the console client appears with the name `console`, and a task that is no message says that it is no part of the conversation. When the folder is opened again, the whole chat of the session is there again, as long as its service runs. When the agent works there at that moment, the window says `The agent works here already. What it did so far is being read.` until it comes to that run. **Stop** works from the beginning on, and the window asks only about what still waits for an answer.

Every folder has a conversation, an approval and limits of its own. Two folders whose paths differ only in the case of a letter are two, where the file system tells them apart as Linux usually does. A link to a folder leads to the session of that folder.

### Text from right to left

A message or an answer in Persian, Arabic or Hebrew reads from right to left, paragraph by paragraph. Code, paths and differences in it read from left to right.

![A Persian conversation with code in it](.media/d2_persian.png)

## What the agent remembers

| What | How it reaches the model with the next message |
|---|---|
| The messages of the user and the answers of the agent | In full, for the whole conversation |
| The last message with everything that the agent read and did for it | In full |
| The steps of the messages before it | Shortened. What the agent needs of a file it reads again |
| Files that changed since the last message, and not through the agent | A note names them, so that the model reads them again |
| A run that was stopped, failed or reached a limit | A note says how it ended and which of its changes nobody verified |

- **The limit of a conversation** is 100,000 characters unless the setting `maxConversationCharacters` names another one. Within a run the oldest steps are shortened first when the conversation reaches it.
- **After a change of the provider, of the model or of the form of the tool calls** the conversation goes on with a digest: the messages, the answers and the names of the changed files, without the steps. The window shows a line that says so. The same happens when what stays in full takes more than three quarters of the limit.
- **The conversation lives in the service.** It ends when its session is closed or the service stops, and with the service of the application that is when the window closes. A history on disk belongs to D3.
- **What the model learns** is what was said in this conversation. The knowledge of M9, documentation and a memory of the workspace, is given to a session when it is opened, which the console client can do and the application does not yet.

## The steps of a run

While the agent works, every step appears below the message. **12 steps** closes and opens them. They close when the next message starts, and the answer stays.

- **A call of a tool** is one line: what the agent does, with which file or command, and what came of it, such as `+3 -1`, `1 of 6 tests failed` or the reason of a failure. A click opens its details: the changes, the messages of the compiler, the tests that failed, the output, and the arguments of the call.
- **A change** opens by itself and shows its difference, with the numbers of the lines. A command that changed files by itself, such as a generator, is shown with their names and without a difference. The agent reads the difference of everything that is not committed with Git, and that call shows it like a change.
- **A build with errors and a run of tests with failures** open by themselves as well, with each error at its file and line, and each failed test with its message.
- **The plan** of the agent shows what is done and what is next.
- **What the model writes between its calls** is shown as text.
- **Red lines** are what the user should know about: a denied call, a call of the model that was tried again, a warning, a limit that was reached.

At the bottom, while the run works, stand what the agent does at this moment and the counts of the run. They are the counts of the agent, as in D1. When it ended, the status, the changed files, the cost and the usage stand below its answer. **Copy** copies the answer as the model wrote it. When another program holds the clipboard at this moment, the window says below the button that the answer was not copied.

## Approving changes

Before a change the agent asks, and the window shows the difference that it wants to write. A yes holds for exactly this content.

![A request that shows the change which it asks for](.media/d2_approval.png)

- **Approve** lets the call run, and **Deny** stops it. The model is told that the user denied it and can go another way.
- **When the file changed while the request waited**, for instance because it was saved in an editor, the call changes nothing, and the agent reads the file again.
- **A call that would change nothing does not ask.** The agent sometimes writes a file again with the text that it has. The file is left alone then, and the details of the step say that nothing changed.
- **A request without an answer** counts as denied at the time that it names, ten minutes after it was asked by default.
- **Another client can answer first.** The step then says who did.
- **A difference is cut** after 200,000 characters and says how many lines are missing. A file that is no text is named without a difference.
- **`<U+202E>` and the like** stand for characters that a screen does not show, or that turn the text around them. A path or a command with such a character is not what it looks like.

### Manual and automatic

**Approval** below the field for the message chooses how the agent asks. The choice counts from the next message on, for this session only.

| What the agent wants to do | Manual | Automatic |
|---|---|---|
| Read files, search, plan, review | Runs | Runs |
| Write or edit a file | Asks | Runs |
| Build, run tests, and ask MSBuild which files a project compiles, which the agent does before it accepts a change | Asks | Runs |
| Delete or move a file, change the version of a package | Asks | Asks |
| Change the Git repository, such as a commit | Asks | Asks |
| Any other command | Asks | Asks |

- **Automatic trusts the code of the repository, and the code that the agent writes into it.** A build and a run of tests execute what the projects and the tests define, also what the agent wrote a moment before without a question, with the rights of your account. Use it in a repository whose code you would build yourself, and stay with **Manual** when you want to see a change before it runs.
- **Automatic overwrites the text of a file without asking**, also of a file that was never committed. The chat shows every difference, and Git has what was committed.
- **Rules count before the mode.** A rule of the settings, such as one that denies every write below `.github`, holds in both, also for the files that an upgrade of a package finds by itself. In no mode does a file tool write below `.git`, also not through a link of the workspace that leads there.
- The settings can name the other modes of M12 as well, `acceptEdits`, `readOnly` and `autonomous`. The window offers a mode of these only when the settings name it.

A default for every session is set in the settings of the service, as the [guide of M12](m12_production_readiness.md) describes, with `"permissions": { "mode": "automatic" }`.

## Limits and cost

**Limits** below the field for the message opens the limits of the session, and **Apply** saves them. They hold for the answer to one message and count from the next message on.

| Limit | Meaning |
|---|---|
| Cost | The most that the calls of the model may cost, in the currency of the prices |
| Time | The most minutes of the run, from its first call of the model on. The time in which a request waits for the user counts |
| Model calls, Tool calls | The most calls of the model and of tools |
| Tokens | The most tokens that go to the model and come from it |

- An empty field leaves the limit to the settings of the service, which it shows. **No limit** means that there is none.
- A run that reaches a limit ends there and says so. The conversation goes on with the next message.
- **The cost needs the prices of the model.** Enter them in the **Settings**, per million tokens of the input and of the output. They are in US dollars unless the settings of the service name another currency. The prices of a model stay when another model is chosen, and each model has its own. Without prices a cost is unknown, and a limit of the cost is refused. A limit that was set before can lose its price, for instance when another model is chosen. No message is answered then, and the window says why. Enter the prices of that model or take the limit back; the approval and the other limits can be changed all the same.
- Beside **New conversation** stand the number of the messages of the conversation and what it cost so far.

The limits and the permission mode of a session end with it. As long as the service runs, they are there again when you open another folder and come back. Every project gets its own in D3. Another client can change them in the same session as well. The window sends only what you change in it, so what the other client changed stays. Limits that you wrote and did not apply go when you open another folder and when the connection to the service is lost. When the answer to a change does not come, the window keeps the approval that it knew and the limits that you wrote, and says that the service may have the change all the same. After **Connect again**, or when you open the folder again, it shows what the service has.

## The same conversation in the console

The console client sends messages into the same session, so a conversation can go on in either of them:

```bash
MTPR.Agent.Cli message "Why does the parser skip the last line?"
MTPR.Agent.Cli message "Fix it, and add a test for it."
MTPR.Agent.Cli message "Something else now." --conversation new
MTPR.Agent.Cli settings --session session-1
```

`message` works in the current directory unless `--workspace` names another one, shows the run live and answers its requests for approval as `run` does. The [guide of the service](m15_agent_service.md#the-console-client) lists the options.

## Working without a model

The provider simulator of M13 answers in place of a provider, as in D1, so no key and no model is needed.

- **With a responder**, a person or a program answers every call of the model. The [guide of D1](d1_desktop_shell.md#with-a-responder) describes the steps; a conversation needs nothing else.
- **With a recorded conversation** the simulator answers as a model answered once. The live round of D2 keeps four of them, and this example replays one with three questions:

  1. Start the simulator with the recording:

     ```bash
     dotnet run --project tools/MTPR.Agent.ProviderSimulator --configuration Release -- serve --replay evaluation/validation/conversations/recordings/first/conversation-questions.json
     ```

  2. Write the settings into a file outside of every repository, such as `~/mtpr/replay.json`:

     ```json
     { "model": "recorded", "toolCalls": "text", "maxIterations": 40, "permissions": { "mode": "readOnly", "rules": [] } }
     ```

  3. Start the application with a service of its own that calls the simulator:

     ```bash
     dotnet run --project src/MTPR.Agent.Desktop -- --data ~/mtpr/replay-data --endpoint-file none --settings ~/mtpr/replay.json --provider local --address http://127.0.0.1:8113/local/v1/
     ```

  4. Open a copy of `evaluation/scenarios/conversation-questions/workspace`, and send the task of `evaluation/scenarios/conversation-questions/scenario.json` and then its two follow-up messages, one after the other.

  The simulator gives every request the next recorded answer. So send the messages as the scenario has them, do not test the connection before, and start the simulator again to play the recording again.

## Limitations

- **A conversation is lost with its service.** The history on disk, projects, and their import and export belong to D3.
- **The application gives its sessions no documentation and no memory of the workspace**, so the knowledge tools are missing there. The console client can open a session with them, and the application then follows it.
- **The review of a message sees everything that is not committed**, also what the user changed himself. Commit what is done before the next piece of work, and the review stays small.
- **What the user changes while a run works** is not noted for the model. Changes between two messages are.
- **After a run that ended early** its changes stay. The next message can end with its answer when it changes nothing itself, so ask for the verification, or go on with the work.
- **The limits hold for one message**, not for the whole conversation. The window shows what the conversation cost.
- **What another client changes in the settings, the approval or the limits** appears in the window when it reads them again: when the settings or the limits are opened, after a change in the window, after connecting again, and when the folder is opened again. A message works with what the service has.
- **Text is selected within one paragraph** of an answer. **Copy** takes the whole answer.
- **Code is shown in one colour.** Its highlighting follows at the end of D3.
- **The chat keeps the last 100 messages and the last 500 steps of each**, and says how many it left out. The agent remembers them all the same.
- The limitations of [D1](d1_desktop_shell.md#limitations) about the key, the saving of the settings, the service, the installer and the displays hold as well.

## Troubleshooting

| The application says | What to do |
|---|---|
| The configuration of the agent is not valid. ... The setting 'model' is missing. | Name the model in the settings and save |
| A cost limit needs the price of the model '...', because a cost that is not known cannot be limited. | Enter the prices of the model in the settings, or empty the field of the limit |
| The message was not sent, because the service did not confirm the settings that were changed before it. ... | Nothing ran. The words after it name the reason. Correct it, or press **Connect again** when the connection is lost, look at the approval and the limits that the window shows, and send the message again |
| ... The service may have taken the change all the same. Connect again or open the folder again to see what it has. | The answer to a change of the approval or of the limits did not come. The window reads them again after **Connect again** and when you open the folder again, and shows then what the service has |
| '...' changed while the call waited for approval, so the call changed nothing. ... | Nothing. The agent reads the file again and asks with the new difference |
| Files below a '.git' directory are changed only by the Git tool. | Nothing. No permission mode lets a file tool write there |
| The conversation goes on with a digest of its ... earlier message(s), because ... | The model knows the messages and the answers, and no steps any more. Say again what matters, or go on |
| Resource limit reached after ... iterations | The line below it names the limit. Raise it under **Limits**, or go on with a smaller step |
| The audit log cannot be opened in '...'. ... | Nothing ran, because the agent does nothing that it cannot record. The words after the directory say what is wrong with it. Repair it, or name another directory in the setting `audit.directory`, and send the message again |
| Failed after ... iterations, and the answer says: The entry '...' could not be written to the audit log: ... | The disk is full, for instance. The run failed, whatever it reached, because its log lacks a step that may have been taken, such as a command. Look at the folder, repair the cause and send the next message. It tells the model that nobody verified what this run changed |
| The answer was not copied. Another program may hold the clipboard at this moment. Try again. | Click **Copy** again. When that does not help, close the program that holds the clipboard, such as a clipboard manager or a remote desktop |
| Something about the connection or the service | See the [troubleshooting of D1](d1_desktop_shell.md#troubleshooting) |
