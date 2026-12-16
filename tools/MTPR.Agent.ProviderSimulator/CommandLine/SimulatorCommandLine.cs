using System.Globalization;
using System.Text;
using System.Text.Json;
using MTPR.Agent.ProviderSimulator.Hosting;
using MTPR.Agent.ProviderSimulator.Models;
using MTPR.Agent.ProviderSimulator.Recordings;

namespace MTPR.Agent.ProviderSimulator.CommandLine;

/// <summary>
/// The commands of the simulator. The command <c>serve</c> runs a simulator; every other command talks to a running one
/// through its control interface, so the database has one owner.
/// </summary>
internal static class SimulatorCommandLine
{
    /// <summary>
    /// The exit code of a command that did what it was asked for.
    /// </summary>
    public const int Succeeded = 0;

    /// <summary>
    /// The exit code of a command that the simulator could not do.
    /// </summary>
    public const int Failed = 1;

    /// <summary>
    /// The exit code of a command line that cannot be understood.
    /// </summary>
    public const int Misused = 2;

    /// <summary>
    /// The text that explains the commands.
    /// </summary>
    public const string Usage = """
        MTPR Agent provider simulator

        Runs a simulator:
          serve [--port <port>] [--database <file>] [--run <name>] [--replay <recording file>] [--strict]
                [--answer-wait <seconds>] [--context-tokens <tokens>] [--stream-delay <milliseconds>]

        Answers as a responder:
          waiting                                   Lists the requests that wait for an answer.
          next [--wait <seconds>] [--full] [--output <file>]
                                                    Shows the oldest waiting request, and waits for one to arrive.
          show <request> [--full] [--output <file>] Shows a request: what it adds to its conversation, or all of it.
                                                    With --output both commands write what they show to the file.
          answer <request> [--text <text> | --file <file>] [--finish stop|length|filter] [--delay <milliseconds>]
                 [--fail status|unreadable|disconnect|too-long] [--status <status>] [--retry-after <seconds>]
                 [--message <text>] [--after-chunks <chunks>]
                                                    Answers a request. Without a text and a failure, the text is read
                                                    from the standard input.

        Works with runs and recordings:
          runs [<run>]                              Lists the runs, or the exchanges of one run.
          run [<name>] [--replay <run>] [--strict]  Starts a run, which new requests are recorded in.
          export <run> [--output <file>]            Writes a run as a recording.
          import <file> [--as <name>]               Stores a recording as a run.

        Every command but serve finds the running simulator through its database: --database <file>, or --address <address>.
        """;

    private const string nothingWaits = "No request waits for an answer.";

    private static readonly string[] clientOptions = ["--address", "--database"];

    private static readonly Dictionary<string, Command> commands = new()
    {
        ["serve"] = new(["--port", "--database", "--run", "--replay", "--answer-wait", "--context-tokens", "--stream-delay"], ["--strict"], serveAsync),
        ["waiting"] = new(clientOptions, [], waitingAsync),
        ["next"] = new([.. clientOptions, "--wait", "--output"], ["--full"], nextAsync),
        ["show"] = new([.. clientOptions, "--output"], ["--full"], showAsync),
        ["answer"] = new(
            [.. clientOptions, "--text", "--file", "--finish", "--delay", "--fail", "--status", "--retry-after", "--message", "--after-chunks"],
            [],
            answerAsync),
        ["runs"] = new(clientOptions, [], runsAsync),
        ["run"] = new([.. clientOptions, "--replay"], ["--strict"], runAsync),
        ["export"] = new([.. clientOptions, "--output"], [], exportAsync),
        ["import"] = new([.. clientOptions, "--as"], [], importAsync),
    };

    /// <summary>
    /// Runs one command with the database that a simulator uses when none is named.
    /// </summary>
    /// <param name="arguments">The command and its options.</param>
    /// <param name="output">Receives what the command has to say.</param>
    /// <param name="error">Receives why the command failed.</param>
    /// <param name="input">Supplies the text of an answer that is not given in another way.</param>
    /// <param name="cancellationToken">Stops the command; this is how a simulator that serves is stopped.</param>
    /// <returns>The exit code.</returns>
    public static Task<int> RunAsync(IReadOnlyList<string> arguments, TextWriter output, TextWriter error, TextReader input, CancellationToken cancellationToken) =>
        RunAsync(arguments, output, error, input, SimulatorOptions.DefaultDatabasePath, cancellationToken);

    /// <summary>
    /// Runs one command.
    /// </summary>
    /// <param name="arguments">The command and its options.</param>
    /// <param name="output">Receives what the command has to say.</param>
    /// <param name="error">Receives why the command failed.</param>
    /// <param name="input">Supplies the text of an answer that is not given in another way.</param>
    /// <param name="defaultDatabasePath">The database that is used when none is named.</param>
    /// <param name="cancellationToken">Stops the command; this is how a simulator that serves is stopped.</param>
    /// <returns>The exit code.</returns>
    public static async Task<int> RunAsync(
        IReadOnlyList<string> arguments,
        TextWriter output,
        TextWriter error,
        TextReader input,
        string defaultDatabasePath,
        CancellationToken cancellationToken)
    {
        try
        {
            var name = arguments.Count > 0 ? arguments[0] : throw new UsageException("A command is missing.");

            if (name is "help" or "--help")
            {
                output.WriteLine(Usage);

                return Succeeded;
            }

            var command = commands.GetValueOrDefault(name) ?? throw new UsageException($"The command '{name}' is not known.");

            await command.RunAsync(
                new(CommandArguments.Parse(arguments.Skip(1), command.ValueOptions, command.FlagOptions), output, input, defaultDatabasePath),
                cancellationToken);

            return Succeeded;
        }
        catch (UsageException exception)
        {
            error.WriteLine(exception.Message);
            error.WriteLine("The command 'help' explains the commands.");

            return Misused;
        }
        catch (Exception exception) when (exception is SimulatorException or IOException or UnauthorizedAccessException)
        {
            // The simulator said why it cannot do this, or a file of the command cannot be read or written.
            error.WriteLine(exception.Message);

            return Failed;
        }
    }

    /// <summary>
    /// Reads the settings of a simulator from the options of the command <c>serve</c>.
    /// </summary>
    /// <exception cref="UsageException">The value of an option is not a number.</exception>
    /// <exception cref="SimulatorException">The recording to replay cannot be used.</exception>
    internal static SimulatorOptions OptionsOf(CommandArguments arguments, TextWriter output, string defaultDatabasePath) =>
        new()
        {
            Port = arguments.Number("--port") ?? SimulatorOptions.DefaultPort,
            DatabasePath = arguments.Value("--database") ?? defaultDatabasePath,
            RunName = arguments.Value("--run"),
            Replay = arguments.Value("--replay") is { } file ? Recording.Load(file) : null,
            Strict = arguments.Has("--strict"),
            AnswerWait = arguments.Number("--answer-wait") is { } seconds ? TimeSpan.FromSeconds(seconds) : SimulatorOptions.DefaultAnswerWait,
            ContextTokens = arguments.Number("--context-tokens"),
            StreamDelay = TimeSpan.FromMilliseconds(arguments.Number("--stream-delay") ?? 0),
            Output = output,
        };

    /// <summary>
    /// Reads an answer from the options of the command <c>answer</c>.
    /// </summary>
    /// <exception cref="UsageException">The value of an option is not one of its values.</exception>
    internal static async Task<SimulatedAnswer> AnswerOfAsync(CommandArguments arguments, TextReader input, CancellationToken cancellationToken)
    {
        var failure = arguments.Value("--fail") is { } kind
            ? new SimulatedFailure
            {
                Kind = valueOf<FailureKind>(kind, "--fail"),
                Status = arguments.Number("--status"),
                RetryAfterSeconds = arguments.Number("--retry-after"),
                Message = arguments.Value("--message"),
                AfterChunks = arguments.Number("--after-chunks"),
            }
            : null;
        var text = arguments.Value("--text") ?? (arguments.Value("--file") is { } file ? await File.ReadAllTextAsync(file, cancellationToken) : null);

        // An answer that is neither given nor a failure is typed or piped in.
        if (text is null && failure is null)
        {
            text = await input.ReadToEndAsync(cancellationToken);
        }

        return new()
        {
            Text = text,
            Finish = arguments.Value("--finish") is { } finish ? valueOf<AnswerFinish>(finish, "--finish") : AnswerFinish.Stop,
            DelayMilliseconds = arguments.Number("--delay") ?? 0,
            Failure = failure,
        };
    }

    private static async Task serveAsync(Invocation invocation, CancellationToken cancellationToken)
    {
        // The simulator and this command write to the same output, each from its own thread.
        var output = TextWriter.Synchronized(invocation.Output);

        await using var simulator = await SimulatorHost.StartAsync(
            OptionsOf(invocation.Arguments, output, invocation.DefaultDatabasePath),
            cancellationToken);

        output.WriteLine("Give a provider of the agent one of these addresses as its base address:");

        foreach (var profile in ProviderProfile.All)
        {
            output.WriteLine($"  {profile.Name,-18} {simulator.UrlOf(profile)}");
        }

        output.WriteLine("Press Ctrl+C to stop.");

        TaskCompletionSource stopped = new(TaskCreationOptions.RunContinuationsAsynchronously);

        await using var registration = cancellationToken.Register(stopped.SetResult);

        await stopped.Task;
        output.WriteLine("The provider simulator stopped.");
    }

    private static async Task waitingAsync(Invocation invocation, CancellationToken cancellationToken)
    {
        using var client = clientOf(invocation);
        var waiting = await client.WaitingAsync(cancellationToken);

        foreach (var exchange in waiting)
        {
            ExchangePrinter.WriteLine(invocation.Output, exchange);
        }

        invocation.Output.WriteLine($"{waiting.Count} request(s) wait for an answer.");
    }

    private static async Task nextAsync(Invocation invocation, CancellationToken cancellationToken)
    {
        using var client = clientOf(invocation);
        var wait = TimeSpan.FromSeconds(invocation.Arguments.Number("--wait") ?? 0);

        show(invocation, await client.NextAsync(wait, cancellationToken));
    }

    private static async Task showAsync(Invocation invocation, CancellationToken cancellationToken)
    {
        var request = requestOf(invocation.Arguments);
        using var client = clientOf(invocation);

        show(invocation, await client.ExchangeAsync(request, cancellationToken));
    }

    // A request is often longer than what a terminal or the tool of an assistant shows, so a command can write it to a file.
    // The file then holds what the latest command found, also when that is nothing, so that nobody reads an old request for a new one.
    private static void show(Invocation invocation, Exchange? exchange)
    {
        var full = invocation.Arguments.Has("--full");

        if (invocation.Arguments.Value("--output") is not { } file)
        {
            write(invocation.Output, exchange, full);

            return;
        }

        using (StreamWriter writer = new(file, append: false, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)) { NewLine = "\n" })
        {
            write(writer, exchange, full);
        }

        invocation.Output.WriteLine(exchange is null ? nothingWaits : $"Request {exchange.Id} was written to '{Path.GetFullPath(file)}'.");
    }

    private static void write(TextWriter output, Exchange? exchange, bool full)
    {
        if (exchange is null)
        {
            output.WriteLine(nothingWaits);
        }
        else
        {
            ExchangePrinter.Write(output, exchange, full);
        }
    }

    private static async Task answerAsync(Invocation invocation, CancellationToken cancellationToken)
    {
        var request = requestOf(invocation.Arguments);
        var answer = await AnswerOfAsync(invocation.Arguments, invocation.Input, cancellationToken);
        using var client = clientOf(invocation);
        var answered = await client.AnswerAsync(request, answer, cancellationToken);

        invocation.Output.WriteLine($"Request {answered.Id} has its answer.");
    }

    private static async Task runsAsync(Invocation invocation, CancellationToken cancellationToken)
    {
        using var client = clientOf(invocation);

        if (invocation.Arguments.Optional(0) is { } run)
        {
            foreach (var exchange in await client.ExchangesAsync(run, cancellationToken))
            {
                ExchangePrinter.WriteLine(invocation.Output, exchange);
            }

            return;
        }

        foreach (var known in await client.RunsAsync(cancellationToken))
        {
            ExchangePrinter.WriteLine(invocation.Output, known);
        }
    }

    private static async Task runAsync(Invocation invocation, CancellationToken cancellationToken)
    {
        using var client = clientOf(invocation);
        var arguments = invocation.Arguments;

        ExchangePrinter.WriteLine(
            invocation.Output,
            await client.StartRunAsync(arguments.Optional(0), arguments.Value("--replay"), arguments.Has("--strict"), cancellationToken));
    }

    private static async Task exportAsync(Invocation invocation, CancellationToken cancellationToken)
    {
        var run = invocation.Arguments.Required(0, "the name of a run");
        using var client = clientOf(invocation);
        var recording = await client.ExportAsync(run, cancellationToken);

        if (invocation.Arguments.Value("--output") is { } file)
        {
            recording.Save(file);
            invocation.Output.WriteLine($"The run '{recording.Run}' with {recording.Exchanges.Count} exchange(s) was written to '{Path.GetFullPath(file)}'.");
        }
        else
        {
            invocation.Output.Write(recording.ToJson());
        }
    }

    private static async Task importAsync(Invocation invocation, CancellationToken cancellationToken)
    {
        var recording = Recording.Load(invocation.Arguments.Required(0, "the file of a recording"));
        using var client = clientOf(invocation);
        var run = await client.ImportAsync(recording, invocation.Arguments.Value("--as"), cancellationToken);

        invocation.Output.WriteLine($"The recording was stored as the run '{run.Name}' with {run.Exchanges} exchange(s).");
    }

    private static long requestOf(CommandArguments arguments)
    {
        var text = arguments.Required(0, "the number of a request");

        return long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            ? number
            : throw new UsageException($"'{text}' is not the number of a request.");
    }

    // The names of a value on the command line are the names that it has in a recording.
    private static T valueOf<T>(string text, string option)
    {
        try
        {
            return JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(text), SimulatorJson.Compact)!;
        }
        catch (JsonException)
        {
            throw new UsageException($"'{text}' is not a value of the option '{option}'.");
        }
    }

    // A command finds the simulator by the address that it is given, or by the file that the simulator wrote next to its database.
    private static SimulatorClient clientOf(Invocation invocation)
    {
        if (invocation.Arguments.Value("--address") is { } named)
        {
            return new(Uri.TryCreate(named, UriKind.Absolute, out var address) ? address : throw new UsageException($"'{named}' is not an address."));
        }

        var database = Path.GetFullPath(invocation.Arguments.Value("--database") ?? invocation.DefaultDatabasePath);

        return new(EndpointFile.Read(EndpointFile.PathFor(database)) ?? throw new SimulatorException(
            SimulatorProblem.Unreachable,
            $"No simulator serves the database '{database}'. Start one with the command 'serve', or name its address with the option --address."));
    }

    /// <summary>
    /// One call of a command.
    /// </summary>
    private sealed record Invocation(CommandArguments Arguments, TextWriter Output, TextReader Input, string DefaultDatabasePath);

    /// <summary>
    /// A command: the options that it knows, and what it does.
    /// </summary>
    private sealed record Command(string[] ValueOptions, string[] FlagOptions, Func<Invocation, CancellationToken, Task> RunAsync);
}
