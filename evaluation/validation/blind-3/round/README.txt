Third blind round of the validation of the MTPR agent (blind-3).

The tools are a Release build of the repository at the commit bea6c11108000b999f047e35208b0758f827da65, and the scenarios are
its scenarios. The scenarios, the runner, the simulator, the relay and the instructions of the responder are those of the rounds
before: only the agent has changed since round 2, by four commits. DESIGN.md says why the round looks as it does, what it asks and
what counts as an answer. plan.json is the round as the script reads it.

The round has six sittings, and one more that is run only in one case:

  B1  chat window   GapGPT6               use-knowledge                                  about 9 to 15 requests
  B2  chat window   DeepSeekV4.1Flash     fix-bug                                        about 11 to 27 requests
  B3  chat window   deepseek.online.free  continued-task                                 about 15 to 20 requests
  A1  assistant     Fable 5.2 MAX         use-knowledge, answer-question, add-feature    about 26 requests, nothing to do by hand
  A2  assistant     Fable 5.2 MAX         fix-bug, denied-call, refactor                 about 28 requests, nothing to do by hand
  A3  assistant     Fable 5.2 MAX         continued-task, generate-tests, change-several-files   about 26 requests
  B2X chat window   DeepSeekV4.1Flash     fix-bug with a limit of six   ONLY when B2 ended at the third answer that was not accepted

Run them in this order. Each sitting is one start of start-round-3.cmd, and a sitting can be done on another day.

Before the first sitting
- Start selftest.cmd once on the machine that runs the round. It needs no model, takes about five minutes, and says whether the
  machine can run a sitting of each kind.
- The machine has the .NET SDK 10 and Git on the path. The script says so when one is missing.
- The packages of the repository are in the package cache of the machine, or in a directory that plan.json names. Nothing is
  downloaded.
- The directory of this round can stay where it is, also on a network share. The runs are written to the local disk:
  %LOCALAPPDATA%\MTPR.Agent\Runs\set-3b (part B) and set-3a (part A). A model reads the path of its workspace, so do not move them
  into a directory whose name says what is tested.
- To change a model of the plan, change plan.json now. After the first run the plan stays as it is.

A sitting with a chat window (B1, B2, B3, B2X)
1. Open the chat application and select the model that the script names. Use it for every chat of the sitting, also for the
   chat of a review.
2. Turn off what was turned off in round 2: web search, memory, custom instructions, canvas or artifacts, attached files. Change
   nothing else: these runs repeat the conditions of round 2. Use no chat of an earlier round, and no memory across chats.
3. Start start-round-3.cmd and press Enter for the sitting that it proposes. A second window opens and runs the agent: only
   watch it. The first window is the relay.
4. Once per sitting the relay checks that a copied answer keeps its code fences.
5. For every request the relay puts the text on the clipboard and says where it belongs:
     open a NEW chat                      start a new chat with the same model, paste, send
     the SAME chat as the last request    paste into the chat that you used last, send
     GO BACK to chat N                    a review was answered in a new chat; go back to the chat before it, paste, send
6. When the answer is complete, copy it with the COPY BUTTON of the answer, never by selecting text with the mouse. Then press
   Enter in the relay.
7. Go on until the relay says that the agent has ended the sitting. The script then asks whether anything happened that the
   rules do not cover, and writes the report and the summary.

A sitting with an assistant (A1, A2, A3)
1. Start start-round-3.cmd on the machine on which the second chat runs, and press Enter for the sitting.
2. Open a NEW chat of the assistant, without a project and without a folder, with the model that the script names.
3. Paste the instructions and send them. The script has put them on the clipboard and names their file.
4. Type nothing else into that chat. When it stops before the end, type only: go on
   When it has lost its rules, paste the instructions again. Count both: the script asks for the number afterwards.
5. Leave both open until the window of the script says how many runs passed. Use a new chat for the next sitting.

Rules of a blind round
- Paste what the relay gives you and nothing else. Add no word of your own.
- Send the answer as the chat wrote it. Do not correct it, shorten it or choose between two versions of it.
- After Enter in the relay an answer is final. Do not regenerate it in the chat afterwards.
- Do not tell a chat what is tested, and use no chat that knows this project.
- A run that ended is not run again, whatever its outcome. A run that you give up is part of the round: the next start asks why.
- A model other than that of the plan is a deviation. Type its name when the script asks; the summary names it.

Good to know
- The agent builds and tests between two requests. "The agent is working" can take a few minutes.
- You can pause for as long as you like while the windows stay open.
- When the window of the relay was closed by mistake, start start-round-3.cmd again: it goes on with the agent that is waiting.
- When all windows of a sitting are closed, the next start runs the scenarios of the sitting that have no result yet. A scenario
  that was interrupted starts again from its beginning, in new chats.
- The first message of a chat has about 16,000 characters. When the chat application does not take it, the same text is in the
  file that the relay names. Stop there and report it.
- start-round-3.cmd -StatusOnly shows what is done and starts nothing.

When the round is done, or when something does not go as this text says
Everything is in %LOCALAPPDATA%\MTPR.Agent\Runs:
  set-3b, set-3a          the runs, each with its result, its recording, its events and its audit log; set-3b\relay holds
                          every text that the relay handed over
  blind-3-report.md       the report of all runs, as the evaluation writes it
  blind-3-summary.md      every run against the questions of DESIGN.md
  blind-3-log.json        the sittings, the models, the runs that were given up and why
Say that the round is done, or what happened. The analysis, the regression tests for what the round shows and the record of the
round in the repository follow from these files.
