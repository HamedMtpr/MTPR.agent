# M12 — Production Readiness: Deployment

- [Back to index](index.md)

## Scope

The agent is a library. It is deployed as part of a host: an application that embeds it, gives it a model provider and a workspace, and shows the user what it does. This guide lists what a host and the machine that it runs on have to provide, so that the agent can work for real. The settings are described in the [operations guide](../operations/m12_production_readiness.md), and what a run leaves behind in the [monitoring guide](../monitoring/m12_production_readiness.md).

The agent has no installer, no service and no container image of its own. Packaging belongs to the host.

## The machine

- **.NET SDK 10.0 and Git on the search path.** The agent builds and tests with the SDK of the machine and reads the history with its Git. Without sandbox settings these are also the only two programs that a command may start.
- **A user for the host.** The commands of the agent run with the rights of the user who started the host. Give that user what the work needs and nothing else.
- **The packages of the projects.** A build restores packages. With an isolation that has no network, the packages have to be in the package cache before the agent builds.

## Directories

Everything that the host keeps for the agent lies outside the workspace. The agent refuses a place inside of it for each of them.

| Directory | Holds | Who writes it |
|-----------|-------|---------------|
| Configuration | The settings of the machine and of the user | An administrator and the user, never the agent |
| Audit logs | One file per start of the host | The host. Ideally nobody else can change it |
| Checkpoints | The state of the engineering tasks of M11 | The host |
| Memory | What the agent remembers about a workspace, from M10 | The host |
| Extensions | The installed extensions of M8 | An administrator |
| Workspace | The repository that the agent works on | The agent, through its tools and its commands |

A command of the agent runs as the user of the host and can therefore reach these directories unless an isolation of the operating system keeps it away. Where the record has to hold against the code of the repository, isolate the commands with a launcher or keep the audit logs where that user cannot change them.

## Secrets

- **The keys of the model providers** are given to the host in its environment or in its own store. The sandbox keeps them out of the environment of the commands, and the agent removes their values from what the model and the logs receive when they come from environment variables with names that look like the names of secrets. A key that the service of a provider repeats when it refuses a request is removed in any case.
- **The key of the audit log** is an environment variable of the host whose name the configuration gives. Without it the host does not start with a configuration that names it.
- **Nothing secret belongs into a configuration file.** The settings in effect can be shown to the user.

## Decisions before the first run

1. **The permission mode and the rules**: what the agent may do without asking, and what it may never do.
2. **The sandbox**: the programs and the environment variables that the builds of the projects need, and whether a launcher isolates the commands.
3. **The limits**: at least a duration and a cost for runs that nobody watches, with the prices of the models that are used.
4. **The audit log**: its directory, its key, and how long the files are kept.
5. **The measurements**: which monitoring system collects the meter of the agent.

## Starting the agent

A host does this in order:

1. It reads the configuration from its files and from the environment. A configuration with a problem is shown to the user with all of its problems, and the agent is not started.
2. It creates the command runner with the sandbox of the configuration for the workspace.
3. It opens the audit log in the configured directory, with the key.
4. It creates the runner with the production options of the configuration, the audit log and, where it has its own, the instruments for the measurements.
5. It runs the task and shows the outcome with its report.

The code of these steps is in the [implementation details](../coding/m12_production_readiness.md#composition).

## Stopping the agent

- **Cancel, do not kill.** A run that is cancelled ends with an outcome, saves the state of its task and stops its command with its child processes.
- **Close the audit log** when the host ends. Its last hash is the value to keep when the completeness of the log has to be shown later.
- **A host that was killed** leaves an audit log that ends with the last entry that reached the disk, and an engineering task whose checkpoint has no outcome. The task is continued by a new run.

## Updating from an earlier version

Three things change for every host, also for one that does not use the production options:

- A path that leads out of the workspace through a link is refused, and the search and the walk over the repository do not follow links. A workspace that relied on a link to a directory outside of it has to contain that directory.
- A command cannot ask for input any more. Its input is closed, and Git fails instead of asking for a user name or a password.
- A model call that fails in an unexpected way, and an unexpected error inside the loop, end the run as failed instead of leaving it as an exception.

Everything else is off until the host passes the production options.

## Platforms

- The agent runs on Windows, macOS and Linux. The default list of environment variables for commands contains what each of them needs.
- Links are recognized in the form of each platform: symbolic links everywhere, and junctions on Windows.
- A launcher is a program of the platform. The agent passes it the command and does not check what it isolates.

## What is not provided

- An isolation of the operating system. The agent starts a launcher that the host configures.
- Storage for the audit logs beyond a directory, their rotation and their deletion.
- An exporter for the measurements.
- Validation with a real model provider. The tests of the agent use a scripted model.
