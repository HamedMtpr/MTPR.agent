using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using MTPR.Agent.Cli.Following;
using MTPR.Agent.Client;

namespace MTPR.Agent.Cli.CommandLine;

/// <summary>
/// The commands of the console client. Each reaches the agent service through the handshake in its endpoint file, so the service runs
/// apart from the client: a run goes on when the client is closed, and the client finds it again with the command attach.
/// </summary>
internal static class CliCommandLine
{
    /// <summary>
    /// The command was done, and a run that it followed succeeded.
    /// </summary>
    public const int Succeeded = 0;

    /// <summary>
    /// The command could not be done.
    /// </summary>
    public const int Failed = 1;

    /// <summary>
    /// The command or its options cannot be understood.
    /// </summary>
    public const int Misused = 2;

    /// <summary>
    /// A run that the command followed ended without success: it failed, it was stopped, or it reached a limit.
    /// </summary>
    public const int NotSucceeded = 3;

    // The audit log of the service records this name for the runs that the console client starts and for the answers that it gives.
    private const string clientName = "console";

    private const string endpointOption = "--endpoint-file";

    private const string usage = """
        Usage: MTPR.Agent.Cli <command> [options]

        Drives the agent service on this machine, which MTPR.Agent.Service runs. A run lives in the service: when the client is closed,
        the run goes on, and attach follows it again.

        Commands:
          message <text>      Sends a message to the conversation of a workspace, shows the run that answers it live, and answers
                              its requests for approval; the next message goes on with what this one left
          run <task>          Starts a task that knows nothing of the runs before it, and shows its run in the same way
          attach              Follows the latest run of a session again, from its start
          sessions            Shows the open sessions and their runs
          close <session>     Closes a session; a run that works in it ends as cancelled
          settings            Shows the settings of the runs
          status              Shows what the service says about itself
          stop                Asks the service to stop

        Options of message:
          --conversation <current|new>  Goes on with the messages before this one, the default, or starts a new conversation
          --workspace, --checkpoints, --documentation, --memory and --approve as for run

        Options of run:
          --workspace <directory>      The workspace; the current directory by default
          --kind <kind>                Runs an engineering task of this kind, such as general, feature, bugFix or refactoring
          --target <project>           The project or solution with which an engineering task is verified
          --id <identifier>            The identifier of an engineering task
          --continue <identifier>      Continues the engineering task with this identifier, in place of a new task
          --checkpoints <directory>    The checkpoints of the engineering tasks of a new session
          --documentation <directory>  Documentation of the workspace for a new session; repeat it for several
          --memory <file>              The memory of the workspace for a new session
          --approve <ask|yes|no>       Asks the user about every request for approval, the default, or approves or denies it

        Options of attach:
          --session <session>          The session; by default the one of the workspace, or the only open one
          --workspace <directory>      The workspace whose session is followed; the current directory by default
          --approve <ask|yes|no>       As for run

        Options of settings:
          --change <file>              Replaces the changes with the settings of a file
          --session <session>          Shows or changes the permission mode and the limits that a session has of its own

        Options of every command:
          --endpoint-file <file>       The handshake of the service; by default endpoint.json in the application data of the user

        Ctrl+C stops the run that message, run or attach follows. The exit code is 0 when the command was done and its run
        succeeded, 1 when the command could not be done, 2 when it cannot be understood, and 3 when its run ended without success.

        """;

    private static readonly Dictionary<string, string[]> commands = new(StringComparer.Ordinal)
    {
        ["message"] = ["--conversation", "--workspace", "--checkpoints", "--documentation", "--memory", "--approve"],
        ["run"] = ["--workspace", "--kind", "--target", "--id", "--continue", "--checkpoints", "--documentation", "--memory", "--approve"],
        ["attach"] = ["--session", "--workspace", "--approve"],
        ["sessions"] = [],
        ["close"] = [],
        ["settings"] = ["--change", "--session"],
        ["status"] = [],
        ["stop"] = [],
    };

    private static readonly JsonSerializerOptions indented = new(ServiceProtocol.Json) { WriteIndented = true };

    /// <summary>
    /// Runs a command.
    /// </summary>
    /// <param name="arguments">The command and its options.</param>
    /// <param name="input">Gives the answers of the user to the requests for approval.</param>
    /// <param name="output">Receives what happens.</param>
    /// <param name="error">Receives what went wrong.</param>
    /// <param name="environment">What the client takes from its process.</param>
    /// <param name="stop">Cancelled when the user presses Ctrl+C.</param>
    /// <returns>The exit code.</returns>
    public static async Task<int> RunAsync(
        string[] arguments,
        TextReader input,
        TextWriter output,
        TextWriter error,
        CliEnvironment environment,
        CancellationToken stop)
    {
        if (arguments is ["--help"] or ["help"])
        {
            output.Write(usage);

            return Succeeded;
        }

        try
        {
            var parsed = parse(arguments);

            return await runAsync(parsed, input, output, environment, stop);
        }
        catch (UsageException exception)
        {
            error.WriteLine(exception.Message);
            error.Write(usage);

            return Misused;
        }
        catch (CommandException exception)
        {
            error.WriteLine(exception.Message);

            return Failed;
        }
        catch (AgentServiceException exception)
        {
            error.WriteLine(exception.Message);

            return Failed;
        }
    }

    private static Arguments parse(string[] arguments)
    {
        if (arguments.Length == 0)
        {
            throw new UsageException("Name a command.");
        }

        var command = arguments[0];

        if (!commands.TryGetValue(command, out var allowed))
        {
            throw new UsageException($"The command '{command}' is not known.");
        }

        List<string> positional = [];
        Dictionary<string, List<string>> named = new(StringComparer.Ordinal);

        for (var index = 1; index < arguments.Length; index++)
        {
            var argument = arguments[index];

            if (!argument.StartsWith("--", StringComparison.Ordinal))
            {
                positional.Add(argument);

                continue;
            }

            if (argument != endpointOption && !allowed.Contains(argument, StringComparer.Ordinal))
            {
                throw new UsageException($"The command {command} has no option {argument}.");
            }

            if (++index == arguments.Length)
            {
                throw new UsageException($"The option {argument} needs a value.");
            }

            if (!named.TryGetValue(argument, out var values))
            {
                values = [];
                named.Add(argument, values);
            }
            else if (argument != "--documentation")
            {
                throw new UsageException($"The option {argument} is given twice.");
            }

            values.Add(arguments[index]);
        }

        // The words of a message and of a task need no quotes; close names its session; the other commands take nothing but options.
        if (command == "close" && positional.Count != 1)
        {
            throw new UsageException("The command close needs the session to close, such as close session-1.");
        }

        if (command is not ("message" or "run" or "close") && positional.Count > 0)
        {
            throw new UsageException($"The command {command} takes no '{positional[0]}'.");
        }

        return new(command, positional, named);
    }

    private static Task<int> runAsync(Arguments arguments, TextReader input, TextWriter output, CliEnvironment environment, CancellationToken stop) =>
        arguments.Command switch
        {
            "message" => startAsync(arguments, messageOf(arguments), input, output, environment, stop),
            "run" => startAsync(arguments, taskOf(arguments), input, output, environment, stop),
            "attach" => attachAsync(arguments, input, output, environment, stop),
            "sessions" => withClientAsync(arguments, environment, client => sessionsAsync(client, output)),
            "close" => withClientAsync(arguments, environment, client => closeAsync(client, arguments.Positional[0], output)),
            "settings" => withClientAsync(arguments, environment, client => settingsAsync(client, arguments, output, environment)),
            "status" => withClientAsync(arguments, environment, client => statusAsync(client, output)),
            _ => withClientAsync(arguments, environment, client => stopServiceAsync(client, output)),
        };

    private static async Task<int> startAsync(
        Arguments arguments,
        TaskRequest task,
        TextReader input,
        TextWriter output,
        CliEnvironment environment,
        CancellationToken stop)
    {
        var mode = modeOf(arguments);
        var workspace = workspaceOf(arguments, environment);
        var documentation = arguments.All("--documentation").Select(directory => fullPath(directory, environment)).ToList();
        var memory = arguments.Value("--memory") is { } file ? fullPath(file, environment) : null;
        var checkpoints = arguments.Value("--checkpoints") is { } directory ? fullPath(directory, environment) : null;
        var knowledge = documentation.Count > 0 || memory is not null ? new KnowledgeRequest(documentation, memory) : null;

        using var client = connect(arguments, environment);
        EventPrinter printer = new(output);

        // A workspace has one session, so a session that is open on it already takes the run.
        var session = (await client.GetSessionsAsync(CancellationToken.None)).FirstOrDefault(open => sameWorkspace(open.Workspace, workspace));
        var opened = session is null;

        session ??= await client.OpenSessionAsync(new(workspace, knowledge, checkpoints), CancellationToken.None);
        printer.Session(session, opened);

        var run = await client.StartRunAsync(session.Id, task, CancellationToken.None);
        var result = await new RunFollower(client, printer, input, mode).FollowAsync(session.Id, run.Id, session.LastSequence, stop);

        return exitCodeOf(result);
    }

    private static async Task<int> attachAsync(Arguments arguments, TextReader input, TextWriter output, CliEnvironment environment, CancellationToken stop)
    {
        var mode = modeOf(arguments);

        using var client = connect(arguments, environment);
        var sessions = await client.GetSessionsAsync(CancellationToken.None);
        var session = sessionOf(sessions, arguments, environment);
        EventPrinter printer = new(output);

        printer.Session(session, opened: false);

        if (session.Runs.Count == 0)
        {
            output.WriteLine($"The session {session.Id} has no run yet.");

            return Succeeded;
        }

        // The events of the session are read from its start, so the user sees the whole run, also what happened while no client followed it.
        var run = session.ActiveRun ?? session.Runs[^1].Id;
        var result = await new RunFollower(client, printer, input, mode).FollowAsync(session.Id, run, 0, stop);

        return exitCodeOf(result);
    }

    private static async Task sessionsAsync(AgentServiceClient client, TextWriter output)
    {
        var sessions = await client.GetSessionsAsync(CancellationToken.None);

        if (sessions.Count == 0)
        {
            output.WriteLine("The agent service has no open session.");
        }

        foreach (var session in sessions)
        {
            output.WriteLine($"{session.Id}  {session.Workspace}");

            foreach (var run in session.Runs)
            {
                var state = run.Result is { } result ? result.Status : run.State;
                var task = run.Task.Kind == "continuation" ? $"continuation of '{run.Task.Identifier}'" : $"{run.Task.Kind}: {run.Task.Text.ReplaceLineEndings(" ")}";

                output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"  {run.Id}  {state}  started {run.StartedAt.ToLocalTime():yyyy-MM-dd HH:mm:ss} by {run.Client}  {task}"));
            }
        }
    }

    private static async Task closeAsync(AgentServiceClient client, string session, TextWriter output)
    {
        await client.CloseSessionAsync(session, CancellationToken.None);
        output.WriteLine($"The session {session} is closed.");
    }

    private static async Task settingsAsync(AgentServiceClient client, Arguments arguments, TextWriter output, CliEnvironment environment)
    {
        var changes = arguments.Value("--change") is { } file ? changesOf(fullPath(file, environment)) : null;
        var settings = arguments.Value("--session") is { } session
            ? await (changes is null
                ? client.GetSessionSettingsAsync(session, CancellationToken.None)
                : client.ChangeSessionSettingsAsync(session, changes, CancellationToken.None))
            : await (changes is null
                ? client.GetSettingsAsync(CancellationToken.None)
                : client.ChangeSettingsAsync(changes, CancellationToken.None));

        output.WriteLine(JsonSerializer.Serialize(settings, indented));
    }

    private static async Task statusAsync(AgentServiceClient client, TextWriter output)
    {
        var service = await client.GetServiceAsync(CancellationToken.None);
        var approvals = service.ApprovalTimeoutSeconds is { } seconds
            ? string.Create(CultureInfo.InvariantCulture, $"wait {seconds:0.###} s for an answer, and then count as denied")
            : "wait for an answer until their run stops";

        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Agent service, protocol {service.Protocol}, agent {service.Agent}"));
        output.WriteLine($"Provider: {service.Provider} at {service.Address}, key {(service.KeySet ? "set" : "not set")}");
        output.WriteLine($"Model: {service.Model ?? "none; the settings cannot be used, see the command settings"}");
        output.WriteLine($"Requests for approval: {approvals}");
        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Open sessions: {service.Sessions}"));
    }

    private static async Task stopServiceAsync(AgentServiceClient client, TextWriter output)
    {
        await client.StopServiceAsync(CancellationToken.None);
        output.WriteLine("The agent service stops. Its sessions are closed, and their runs end as cancelled.");
    }

    private static async Task<int> withClientAsync(Arguments arguments, CliEnvironment environment, Func<AgentServiceClient, Task> command)
    {
        using var client = connect(arguments, environment);

        await command(client);

        return Succeeded;
    }

    private static TaskRequest messageOf(Arguments arguments)
    {
        if (arguments.Positional.Count == 0)
        {
            throw new UsageException("The command message needs a text, such as message \"What does the parser do?\"");
        }

        var startsConversation = arguments.Value("--conversation") switch
        {
            null or "current" => false,
            "new" => true,
            var other => throw new UsageException($"The option --conversation takes current or new, not '{other}'."),
        };

        return TaskRequest.Message(string.Join(' ', arguments.Positional), startsConversation);
    }

    private static TaskRequest taskOf(Arguments arguments)
    {
        var text = string.Join(' ', arguments.Positional);
        var engineering = arguments.Value("--kind") is not null || arguments.Value("--target") is not null || arguments.Value("--id") is not null;

        if (arguments.Value("--continue") is { } identifier)
        {
            return text.Length == 0 && !engineering
                ? TaskRequest.Continuation(identifier)
                : throw new UsageException("A continuation takes no task, no kind, no target and no identifier: it goes on with the task of its checkpoint.");
        }

        if (text.Length == 0)
        {
            throw new UsageException("The command run needs a task, such as run \"Add a test for the parser.\"");
        }

        return engineering
            ? TaskRequest.Engineering(text, arguments.Value("--kind"), arguments.Value("--target"), arguments.Value("--id"))
            : TaskRequest.Coding(text);
    }

    private static ApprovalMode modeOf(Arguments arguments) =>
        arguments.Value("--approve") switch
        {
            null or "ask" => ApprovalMode.Ask,
            "yes" => ApprovalMode.Yes,
            "no" => ApprovalMode.No,
            var other => throw new UsageException($"The option --approve takes ask, yes or no, not '{other}'."),
        };

    private static SessionInfo sessionOf(IReadOnlyList<SessionInfo> sessions, Arguments arguments, CliEnvironment environment)
    {
        if (arguments.Value("--session") is { } id)
        {
            return sessions.FirstOrDefault(session => session.Id == id) ?? throw new CommandException($"The agent service has no open session '{id}'.");
        }

        var workspace = workspaceOf(arguments, environment);

        if (sessions.FirstOrDefault(session => sameWorkspace(session.Workspace, workspace)) is { } found)
        {
            return found;
        }

        return (sessions.Count, arguments.Value("--workspace")) switch
        {
            (1, null) => sessions[0],
            (_, null) => throw new CommandException(
                $"No session of the agent service is open on '{workspace}', and it has {sessions.Count} open sessions. Name one with --session or --workspace."),
            _ => throw new CommandException($"No session of the agent service is open on '{workspace}'."),
        };
    }

    private static AgentServiceClient connect(Arguments arguments, CliEnvironment environment)
    {
        var file = arguments.Value(endpointOption) is { } named ? fullPath(named, environment) : environment.EndpointFile;
        ServiceHandshake? handshake;

        try
        {
            handshake = EndpointFile.Read(file);
        }
        catch (FormatException exception)
        {
            throw new CommandException($"The endpoint file '{file}' holds no handshake of the agent service. {exception.Message}");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new CommandException($"The endpoint file '{file}' of the agent service cannot be read. {exception.Message}");
        }

        return handshake is null
            ? throw new CommandException($"No agent service runs: the endpoint file '{file}' does not exist. Start the service with MTPR.Agent.Service.")
            : new(handshake, clientName);
    }

    private static JsonObject changesOf(string file)
    {
        string text;

        try
        {
            text = File.ReadAllText(file);
        }
        catch (IOException exception)
        {
            throw new CommandException($"The file '{file}' cannot be read. {exception.Message}");
        }

        try
        {
            return JsonNode.Parse(text) as JsonObject ?? throw new CommandException($"The file '{file}' holds no settings: its JSON is not an object.");
        }
        catch (JsonException exception)
        {
            throw new CommandException($"The file '{file}' holds no settings: it is not JSON. {exception.Message}");
        }
    }

    private static int exitCodeOf(ResultInfo result) => result.Status == "succeeded" ? Succeeded : NotSucceeded;

    private static string workspaceOf(Arguments arguments, CliEnvironment environment) =>
        Path.TrimEndingDirectorySeparator(fullPath(arguments.Value("--workspace") ?? ".", environment));

    // The service compares workspaces without regard to case, as the file systems of Windows and macOS do.
    private static bool sameWorkspace(string open, string workspace) => string.Equals(open, workspace, StringComparison.OrdinalIgnoreCase);

    private static string fullPath(string path, CliEnvironment environment) => Path.GetFullPath(path, environment.CurrentDirectory);

    private sealed record Arguments(string Command, IReadOnlyList<string> Positional, Dictionary<string, List<string>> Named)
    {
        public string? Value(string name) => Named.TryGetValue(name, out var values) ? values[0] : null;

        public List<string> All(string name) => Named.TryGetValue(name, out var values) ? values : [];
    }
}
