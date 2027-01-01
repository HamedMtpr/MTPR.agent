# M12 — Production Readiness: Operations

- [Back to index](index.md)

## Scope

This guide is for the person who runs a host of the agent: an application that embeds the agent and lets it work on repositories. It describes the settings of the agent, how to choose them, and what to do when a run stops. How the parts are designed is described in the [implementation details](../coding/m12_production_readiness.md), what to prepare on a machine in the [deployment guide](../deployment/m12_production_readiness.md), and what a run leaves behind in the [monitoring guide](../monitoring/m12_production_readiness.md).

## Where the settings come from

- **Files.** The host names the configuration files, the most general one first, for example a file for the machine and a file for the user. A file that does not exist is skipped. A file is a JSON object; an unknown setting is an error.
- **Environment variables.** A variable whose name starts with `MTPR_AGENT_` sets one setting with a single value and wins over the files. The names of the sections and of the setting follow the prefix, separated by two underscores, in any case: `MTPR_AGENT_LIMITS__MAXCOST=5` sets `limits.maxCost`, `MTPR_AGENT_MODEL=gpt-4o` sets `model`, and `MTPR_AGENT_VERIFYCHANGE=true` sets `verifyChange`. Lists, rules, prices and the variables of the sandbox are set in a file.
- **Merging.** A later file replaces single settings of an earlier one. Sections are merged setting by setting. A list, such as the rules, is replaced as a whole.
- **Outside the workspace.** A configuration file must not lie inside the workspace that the agent works on. The agent refuses to work with it there, because the repository or the agent itself could then decide what the agent may do.
- **Mistakes.** The configuration is checked before the agent starts. Every problem is reported at once, with the file or the variable and the setting that it is about, and the agent does not start with a configuration that has one.

## Settings

Only `model` is required.

### Agent loop

| Setting | Type | Default | Meaning |
|---------|------|---------|---------|
| `model` | text | — | The identifier of the model |
| `maxIterations` | whole number | 25 | The most iterations of the loop in one run |
| `maxConsecutiveFailures` | whole number | 3 | Iterations in a row without a successful tool call that stop a run. A final answer that is not accepted is such an iteration |
| `temperature` | number | provider default | The sampling temperature |
| `maxOutputTokens` | whole number | provider default | The most tokens of one answer |
| `maxConversationCharacters` | whole number | no limit for a task, 100000 for a conversation of several messages | The characters of the conversation beyond which old messages are shortened. See [D2](d2_agent_chat_ui.md#what-the-agent-remembers) |
| `toolCalls` | `text`, `native` or `auto` | `text` | How the agent calls its tools: in its text protocol, in the native form of the provider, or natively with the text protocol for a service that refuses the tools. See [M16](m16_native_tool_calling.md) |
| `verifyChange` | `true` or `false` | `false` | Whether the agent is offered `verify_change`, which builds, tests and reviews a change in one call. An agent in the read-only mode is never offered it. See [M17](m17_verified_workflows.md) |

### `permissions`

| Setting | Type | Default | Meaning |
|---------|------|---------|---------|
| `mode` | `default`, `automatic`, `acceptEdits`, `readOnly` or `autonomous` | `default` | What happens to a call that no rule describes |
| `rules` | list of rules | none | Decisions for the calls of a tool or for a kind of access |

A rule has these settings:

| Setting | Type | Meaning |
|---------|------|---------|
| `tool` | text | A pattern for the names of the tools that the rule is for. Either `tool` or `access` is given |
| `access` | `read`, `write`, `execute`, `state` or `extension` | The kind of access that the rule is for |
| `pattern` | text | A pattern for the path, the command line or the Git operation of a call. Without it the rule is for every call |
| `decision` | `allow`, `ask` or `deny` | What the rule says. Required |

### `sandbox`

| Setting | Type | Default | Meaning |
|---------|------|---------|---------|
| `allowedExecutables` | list of text | `dotnet`, `git` | The programs that may run, as the agent names them, without a file extension |
| `inheritedVariables` | list of text | see below | The environment variables of the agent that a command sees. Replaces the default list |
| `additionalInheritedVariables` | list of text | none | Variables that a command sees in addition to the list |
| `variables` | object of text | none | Variables that every command gets with a fixed value |
| `commandTimeoutSeconds` | number | 300 | The longest time of one command |
| `maxOutputCharacters` | whole number | 400000 | The characters that are kept of each output stream of a command |
| `launcher.fileName` | text | none | A program that starts every command inside an isolation of the operating system |
| `launcher.arguments` | list of text | none | The arguments of the launcher, in front of the command |

A name in a list of variables can end with `*`. The default list holds what the operating system, the .NET SDK, NuGet, MSBuild and Git need: the search path, the directories of the user and of the system, the temporary directories, the locale, the certificates, and the variables whose names start with `DOTNET_`, `NUGET_` or `MSBUILD`.

### `limits`

| Setting | Type | Default | Meaning |
|---------|------|---------|---------|
| `maxDurationSeconds` | number | no limit | The longest time of a run, from its first model call or tool call |
| `maxTotalTokens` | whole number | no limit | The prompt and completion tokens of all model calls |
| `maxCost` | number | no limit | The price of those tokens, in the currency of the prices. Needs a price for the model |
| `maxModelCalls` | whole number | no limit | The number of model calls |
| `maxToolCalls` | whole number | no limit | The number of tool calls, including refused ones. The steps of a composite call such as `verify_change` count, and the composite call itself not |
| `maxToolOutputCharacters` | whole number | no limit | The characters of one tool result that the model receives |

### `retry`

| Setting | Type | Default | Meaning |
|---------|------|---------|---------|
| `maxAttempts` | whole number | 4 | The attempts of one model call, including the first |
| `initialDelaySeconds` | number | 1 | The wait before the second attempt. It doubles with every further attempt |
| `maxDelaySeconds` | number | 30 | The longest wait between two attempts |

### `pricing`

| Setting | Type | Default | Meaning |
|---------|------|---------|---------|
| `currency` | text | `USD` | The currency of the prices |
| `models` | object | none | For every model identifier the `inputPerMillionTokens` and the `outputPerMillionTokens`. An identifier can end with `*` |

### `audit` and `secrets`

| Setting | Type | Default | Meaning |
|---------|------|---------|---------|
| `audit.directory` | text | none | The directory of the audit logs. A relative path is resolved from the directory in which the host runs |
| `audit.keyVariable` | text | none | The name of the environment variable that holds the key of the audit log. The variable must be set |
| `secrets.environmentVariables` | list of text | see below | Patterns for the names of the environment variables whose values are secrets |

By default the value of a variable is a secret when its name contains `KEY`, `TOKEN`, `SECRET`, `PASSWORD`, `PASSWD`, `CREDENTIAL` or `CONNECTIONSTRING`, in any case, and when it has at least eight characters.

## Example

A file for the machine sets what holds for everybody:

```json
{
  "model": "gpt-4o-mini",
  "maxIterations": 60,
  "maxConversationCharacters": 400000,
  "permissions": {
    "mode": "acceptEdits",
    "rules": [
      { "tool": "build_project", "decision": "allow" },
      { "tool": "run_tests", "decision": "allow" },
      { "tool": "evaluate_project", "decision": "allow" },
      { "tool": "git", "pattern": "commit", "decision": "ask" },
      { "access": "write", "pattern": "deploy/**", "decision": "deny" },
      { "access": "read", "pattern": "**/secrets.json", "decision": "deny" }
    ]
  },
  "sandbox": {
    "additionalInheritedVariables": ["HTTPS_PROXY", "NO_PROXY"],
    "commandTimeoutSeconds": 900
  },
  "limits": { "maxDurationSeconds": 3600, "maxCost": 2, "maxToolOutputCharacters": 60000 },
  "pricing": {
    "models": {
      "gpt-4o-mini": { "inputPerMillionTokens": 0.15, "outputPerMillionTokens": 0.6 },
      "gpt-4o": { "inputPerMillionTokens": 2.5, "outputPerMillionTokens": 10 }
    }
  },
  "audit": { "directory": "/var/log/mtpr-agent", "keyVariable": "MTPR_AUDIT_KEY" }
}
```

A file of the user changes single settings, and a variable changes one more for a single start:

```json
{ "model": "gpt-4o", "limits": { "maxCost": 5 } }
```

```bash
MTPR_AGENT_LIMITS__MAXCOST=10
```

The prices in the example are placeholders. The agent knows no prices, so take them from the price list of the provider.

## Choosing permissions

| When | Mode | Rules to consider |
|------|------|-------------------|
| A person watches and answers every question | `default` | None |
| A person is there for what is risky, and everything else needs no confirmation | `automatic` | Ask or deny for the paths that must not change without a word, such as `deploy/**` |
| A person watches, and edits need no confirmation | `acceptEdits` | Allow the build, the tests and the evaluation of a project, so that only other commands ask |
| The agent should look and explain, and change nothing | `readOnly` | None |
| Nobody watches | `autonomous` | Deny what must never happen, and prefer a launcher that isolates the commands |

- **What a rule is compared with.** For the file tools the path relative to the workspace root, with forward slashes. When a link inside the workspace is on the way, the place behind the link counts as well: a rule that denies `secrets/**` also holds for a link `docs/shared` that leads there, and a rule that allows `docs/**` does not allow what the link leads to. `update_package` finds the files that hold the version of a package by itself. Since D2 a rule that asks or denies also holds for every file that it would change: one that denies `Directory.Packages.props` keeps an upgrade from changing this file. For `build_project`, `run_tests` and `verify_change` the path of the project or solution, in which a backslash and `/` mean the same on every system. For `run_command` the command line. For `git` the operation: `status`, `diff`, `log`, `show`, `blame`, `branch`, `summary`, `add`, `commit` or `create_branch`.
- **Patterns for paths.** `*` stays inside one directory, `**` spans directories: `src/*.cs` is for the files directly in `src`, `src/**` for everything below it, and `**/secrets.json` for that file anywhere.
- **Patterns for commands.** `*` stands for any characters: `dotnet test*` is for every command line that starts with these words.
- **Deny wins.** When several rules describe a call, the most restrictive one decides, whatever file it came from. A later file can only remove a rule by replacing the whole list.
- **A rule for a path protects it from the file tools and from `update_package`, not from commands and the tools of extensions.** A command that a rule allows or that somebody approves can change the same file: `git apply`, for example, writes wherever its patch says. Where a path must not change, let `run_command` ask and read what is asked, or deny it, and isolate the commands with a launcher that gives them the path without the right to write.
- **The build, the tests and the evaluation of a project** execute code of the repository. In the modes `default` and `acceptEdits` they ask, unless a rule allows them; in the modes `automatic` and `autonomous` they run. The evaluation is not a tool of the model: the completion check runs it under the name `evaluate_project` to learn which files a project compiles, and a rule for that name decides it.
- **The mode `automatic`** came with D2. It lets the agent change and create text files, build, test and evaluate a project without a question. It asks for what loses something, reaches further than the task or is chosen freely by the agent: deleting and moving files, changing the version of a package, changing the repository with Git, every command, and the tools of extensions that change files. It trusts the code of the repository, which the build and the tests execute.
- **Nobody answers in the autonomous mode.** A rule with the decision `ask` still asks. Without a person the host has to answer, usually with a denial.
- **A refused call is told to the model**, which then works without it. An agent that keeps trying what is refused is stopped after `maxConsecutiveFailures` iterations.
- **The read-only mode** suits the coding runner, which then ends a run with the answer of the model and tells the model so in its instructions. An engineering task needs to build and test and cannot complete in this mode.

## Running commands

- **Programs.** A command starts only when its program is in `allowedExecutables`. A project that needs another program, such as `node`, needs it there and in the command policy of the host.
- **Environment.** A command does not see the variables of the agent that are not listed, which keeps the keys of the providers away from the code of the repository. A build that needs a proxy, a package feed token or a tool path gets the variable through `additionalInheritedVariables`. A variable that is listed there is visible to every command.
- **Time and output.** A command that runs longer than `commandTimeoutSeconds` is stopped with its child processes. Of a long output the beginning and the end are kept.
- **Isolation.** Without a launcher a command runs with the rights of the user who started the host and can use the network. A launcher puts every command into an isolation of the operating system. In its arguments `{workspace}` is replaced by the workspace root and `{workingDirectory}` by the directory in which the command starts.

The following launchers are starting points that are not part of the tests of the agent. A build needs more than the workspace: the SDK, the package cache, a temporary directory and, for a restore, the network. Try a launcher with the builds of the project before relying on it.

```json
{
  "sandbox": {
    "launcher": {
      "fileName": "bwrap",
      "arguments": [
        "--ro-bind", "/", "/", "--dev", "/dev", "--proc", "/proc", "--tmpfs", "/tmp",
        "--bind", "{workspace}", "{workspace}", "--chdir", "{workingDirectory}", "--die-with-parent", "--"
      ]
    }
  }
}
```

```json
{
  "sandbox": {
    "launcher": {
      "fileName": "docker",
      "arguments": [
        "run", "--rm", "--network", "none", "-v", "{workspace}:{workspace}", "-w", "{workingDirectory}",
        "mcr.microsoft.com/dotnet/sdk:10.0"
      ]
    }
  }
}
```

With a launcher the environment that the sandbox prepares belongs to the launcher. Whether the command inside the isolation sees it depends on the launcher: a container, for example, gets only the variables that are passed to it.

## Limits and cost

- **Set a limit on the duration and on the cost** for every run that nobody watches. Without limits a run ends only when the model finishes, when it uses its iterations, or when it fails.
- **A cost limit needs the price of the model.** Without the price the agent does not start, because it could not keep the limit.
- **Limits are checked between steps.** A run exceeds a limit by what its last step used.
- **When a limit is reached**, the run ends with the status `ResourceLimitReached` and a summary such as `The run reached its limit of 2 USD: it used 2.0135.` The work up to that point is in the workspace.
- **Continuing.** An engineering task is continued from its checkpoint by starting the host again, with a higher limit when needed, and continuing the task. The new run starts from zero: the limits are for one run, not for a task.
- **Estimates.** When a provider reports no tokens, the agent estimates them and says so in the report. The cost is then an estimate too.

## When a run stops

| What the outcome or the log says | Why | What to do |
|----------------------------------|-----|------------|
| `The run reached its limit of …` or `its time limit of …` | A limit of the run is used up | Raise the limit, or continue the task with a new run |
| `Stopped after 3 consecutive iterations without a successful tool call.` | The model kept calling what failed or what the permissions refuse, or wrote its tool calls in a form that the agent does not read | Look at the refused calls and at the warnings in the log, and allow what the task needs or give the task to a mode that fits it |
| `Stopped after 3 consecutive iterations without a successful tool call. The task is not complete: …` | The model gave its final answer again and again while the completion criteria were not met | Read what is missing. Continue the task, or remove what the model cannot resolve, such as a review that stays incomplete |
| `Language model call failed: … status 429` after retries | The provider is busy for longer than the retries wait | Raise `maxAttempts` or `maxDelaySeconds`, or run later |
| `Language model call failed: … status 401` | The provider rejects the key | Correct the key. Such a failure is not retried |
| `The sandbox does not allow the program '…'.` | A command needs a program that is not listed | Add it to `allowedExecutables` when it should run |
| A build fails only when the agent runs it | The build needs an environment variable that is not inherited | Add the variable to `additionalInheritedVariables` |
| `Path '…' leads outside the workspace through a link.` | A link in the repository names a place outside of it | Give the agent a workspace that contains what it needs |
| `Path '…' holds a character that the name of a file cannot have.` | The model named a path with a null character, or on Windows with a colon after the drive, which names a stream of a file and not the file | Nothing. The model reads the message and names the file |
| `A test filter holds no double quote and does not start with '@' or '-'.` | The model wrote a filter in which the command line of .NET would read more than a filter | Nothing. The model reads the message and names the tests by a part of their name |
| `fatal: cannot use bare repository '…' (safe.bareRepository is 'explicit')` | The workspace has no repository of its own, and the files in its root look like the inside of one | Open the working tree of the repository. When nobody put these files there on purpose, remove them |
| `The permissions do not allow this call.` | A rule or the mode denies the call | Nothing, when that is intended. Otherwise change the rule that the message names |
| `A cost limit needs the price of the model '…'` | `limits.maxCost` is set without a price | Add the model to `pricing.models` |
| `The audit log must lie outside the workspace` or `The configuration file '…' lies inside the workspace` | A file of the host lies where the agent could change it | Move it out of the workspace |
| `The run stopped because of an unexpected error: …` | Something outside the task failed, such as a full disk | Remove the cause, and continue the task |
| `The audit log cannot be opened in '…'. …` | The directory is not writable | Repair it. The agent does not work without its audit log |
| `The entry '…' could not be written to the audit log: …` | The disk is full, or the file cannot be reached any more | Look at the workspace first: an entry such as `command.executed` is written after its step, so the step was taken. Then repair the cause, and continue the task |

## Routine work

- **Audit logs.** Every start of the host writes a new file into the audit directory; only a start that was refused before its first entry leaves none. The files are never deleted by the agent; archive and delete them by the rules of the organization. How to verify a file is described in the [monitoring guide](../monitoring/m12_production_readiness.md).
- **The key of the audit log.** Keep it where the agent cannot read it back from a file, and do not change it while old logs still have to be verified: a log is verified with the key that it was written with.
- **Prices.** Update the prices when the provider changes them. The agent does not check them.
- **Rules.** After changing the rules, start one run and look at the decisions in the audit log before leaving the agent alone.
