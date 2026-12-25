using System.Globalization;
using MTPR.Agent.Core.Runners;
using MTPR.Agent.Core.Security;
using MTPR.Agent.Evaluation.Providers;
using MTPR.Agent.Evaluation.Reporting;
using MTPR.Agent.Evaluation.Running;
using MTPR.Agent.Evaluation.Scenarios;
using MTPR.Agent.Evaluation.Verification;
using MTPR.Agent.ProviderSimulator;
using MTPR.Agent.ProviderSimulator.CommandLine;

namespace MTPR.Agent.Evaluation.CommandLine;

/// <summary>
/// The commands of the evaluation: they list and run the scenarios, write the report of their runs, and compare a provider with its service.
/// </summary>
internal static class EvaluationCommandLine
{
    /// <summary>
    /// The exit code of a command that did what it was asked for. For the command <c>run</c> every run passed its checks.
    /// </summary>
    public const int Succeeded = 0;

    /// <summary>
    /// The exit code of a command that could not do what it was asked for.
    /// </summary>
    public const int Failed = 1;

    /// <summary>
    /// The exit code of a command line that cannot be understood.
    /// </summary>
    public const int Misused = 2;

    /// <summary>
    /// The exit code of a command that did its work and found that a run did not pass its checks, or that a service does not answer as expected.
    /// </summary>
    public const int NotPassed = 3;

    /// <summary>
    /// The name of the report that the command <c>run</c> writes into the directory of its runs. It covers every run of the directory.
    /// </summary>
    public const string ReportFileName = "report.md";

    /// <summary>
    /// The text that explains the commands.
    /// </summary>
    public const string Usage = """
        MTPR Agent evaluation

        Runs scenarios with the agent as a host assembles it, and checks what every run left behind:
          list                                      Lists the scenarios.
          run <scenario>... | --all                 Runs scenarios. A responder answers the agent through the provider simulator,
              [--replay <file or directory>]        or a recording does: a file, or a directory with <scenario>.json for every scenario
                                                    (--all then runs the scenarios that have one there),
              [--live [--address <address>]         or the service of the provider does, with its key in an environment variable.
                      [--key-variable <variable>]]  Every run leaves a recording of its model calls, one with a service as well.
              [--through-service]                   With --through-service every run works in a session of the agent service,
                                                    which the runner starts for it and drives through the protocol.
              [--settings <file>]                   --settings adds a configuration file to every run, such as the prices and the
                                                    limits of a run against a service.
              [--provider <name>] [--model <model>] [--timeout <seconds>] [--port <port>]
              [--workflow]                          With --workflow the workflow of every scenario does its routine without a model,
                                                    a provider or a key, in place of the agent; --all then runs the scenarios that have one.
              [--output <directory>] [--label <text>] [--repeat <count>]
          report <directory>... [--output <file>]   Writes the report of the runs that lie in the directories.

        Compares a provider with its real service:
          probe <provider> [--address <address>] [--model <model>] [--key-variable <variable>] [--timeout <seconds>]

        The scenarios are those of 'evaluation/scenarios' in the current directory or in a directory above it;
        --scenarios <directory> names another place. The providers are 'gapgpt', 'openai', 'openai-compatible', 'local', 'anthropic' and 'google'.
        """;

    private const string simulatedModel = "simulated-model";
    private const string probeModel = "gpt-4o-mini";
    private const string scenariosOption = "--scenarios";

    // A responder is an assistant or a person, who takes minutes for an answer. A service and a recording answer in seconds.
    private const int responderSeconds = 1800;
    private const int serviceSeconds = 300;
    private const int probeSeconds = 60;

    // The tests of a check build a copy of the workspace from nothing.
    private static readonly TimeSpan checkTimeout = TimeSpan.FromMinutes(15);

    private static readonly Dictionary<string, Command> commands = new()
    {
        ["list"] = new([scenariosOption], [], listAsync),
        ["run"] = new(
            [scenariosOption, "--output", "--label", "--repeat", "--provider", "--model", "--timeout", "--port", "--replay", "--address", "--key-variable", "--settings"],
            ["--all", "--live", "--through-service", "--workflow"],
            runAsync),
        ["report"] = new(["--output"], [], reportAsync),
        ["probe"] = new(["--address", "--model", "--key-variable", "--timeout"], [], probeAsync),
    };

    /// <summary>
    /// Runs one command in the environment of this process.
    /// </summary>
    /// <param name="arguments">The command and its options.</param>
    /// <param name="output">Receives what the command has to say.</param>
    /// <param name="error">Receives why the command failed.</param>
    /// <param name="cancellationToken">Stops the command.</param>
    /// <returns>The exit code.</returns>
    public static Task<int> RunAsync(IReadOnlyList<string> arguments, TextWriter output, TextWriter error, CancellationToken cancellationToken) =>
        RunAsync(arguments, output, error, EvaluationEnvironment.OfProcess(), cancellationToken);

    /// <summary>
    /// Runs one command.
    /// </summary>
    /// <param name="arguments">The command and its options.</param>
    /// <param name="output">Receives what the command has to say.</param>
    /// <param name="error">Receives why the command failed.</param>
    /// <param name="environment">What the command takes from the process that it runs in.</param>
    /// <param name="cancellationToken">Stops the command.</param>
    /// <returns>The exit code.</returns>
    public static async Task<int> RunAsync(
        IReadOnlyList<string> arguments,
        TextWriter output,
        TextWriter error,
        EvaluationEnvironment environment,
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

            // The agent, the simulator and the command write to the same output, each from its own thread.
            return await command.RunAsync(
                new(CommandArguments.Parse(arguments.Skip(1), command.ValueOptions, command.FlagOptions), TextWriter.Synchronized(output), environment),
                cancellationToken);
        }
        catch (UsageException exception)
        {
            error.WriteLine(exception.Message);
            error.WriteLine("The command 'help' explains the commands.");

            return Misused;
        }
        catch (Exception exception) when (exception is EvaluationException or SimulatorException or IOException or UnauthorizedAccessException)
        {
            // The evaluation said why it cannot do this, or a file of the command cannot be read or written.
            error.WriteLine(exception.Message);

            return Failed;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            error.WriteLine("The evaluation was stopped.");

            return Failed;
        }
    }

    private static Task<int> listAsync(Invocation invocation, CancellationToken cancellationToken)
    {
        var catalog = catalogOf(invocation);

        foreach (var scenario in catalog.Scenarios)
        {
            var kind = scenario.IsConversation ? "Conversation" : scenario.Kind?.ToString() ?? "Coding";

            invocation.Output.WriteLine($"{scenario.Name,-22} {kind,-16} {scenario.Title}");
        }

        invocation.Output.WriteLine($"{catalog.Scenarios.Count} scenario(s) in '{catalog.Directory}'.");

        return Task.FromResult(Succeeded);
    }

    private static async Task<int> runAsync(Invocation invocation, CancellationToken cancellationToken)
    {
        var (arguments, output, environment) = invocation;
        var catalog = catalogOf(invocation);
        var names = positionalsOf(arguments);

        if (arguments.Has("--all") == names.Count > 0)
        {
            throw new UsageException("The command needs the names of the scenarios to run, or the option --all.");
        }

        IReadOnlyList<Scenario> scenarios = names.Count == 0 ? catalog.Scenarios : [.. names.Select(catalog.Find)];
        var workflow = arguments.Has("--workflow");

        if (workflow)
        {
            scenarios = withWorkflows(arguments, scenarios, all: names.Count == 0);
        }
        else if (names.Count == 0 && arguments.Value("--replay") is { } replay)
        {
            scenarios = withRecordings(scenarios, Path.GetFullPath(replay, environment.CurrentDirectory), output);
        }

        var repeat = positive(arguments, "--repeat") ?? 1;
        var started = environment.TimeProvider.GetUtcNow().UtcDateTime.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        var outputDirectory = Path.GetFullPath(arguments.Value("--output") ?? Path.Combine(environment.DataDirectory, started), environment.CurrentDirectory);
        var commandSettings = arguments.Value("--settings") is { } named ? settingsFileOf(Path.GetFullPath(named, environment.CurrentDirectory)) : null;

        await using var source = workflow ? new WorkflowSource() : await sourceOfAsync(invocation, outputDirectory, cancellationToken);

        ScenarioRunner runner = new(new ProcessCommandRunner(checkTimeout), environment.Variables, environment.TimeProvider, output, arguments.Has("--through-service"));
        EvaluationSession session = new(runner, source);
        var results = await session.RunAsync(scenarios, catalog.SettingsFile, commandSettings, outputDirectory, repeat, arguments.Value("--label"), cancellationToken);
        var report = Path.Combine(outputDirectory, ReportFileName);

        // The report covers every run of the directory, also the runs of earlier commands: a validation takes more than one sitting.
        File.WriteAllText(report, QualityReport.Write(QualityReport.Read([outputDirectory])));
        output.WriteLine($"{results.Count(result => result.Passed)} of {results.Count} run(s) passed. The report of the directory is '{report}'.");

        return results.All(result => result.Passed) ? Succeeded : NotPassed;
    }

    private static string settingsFileOf(string path) =>
        File.Exists(path) ? path : throw new EvaluationException($"The settings file '{path}' does not exist.");

    // A workflow calls no model and runs in this process, so it takes no option of a model or of the agent service. A scenario that is named
    // has to have a workflow, and --all stands for the scenarios that have one.
    private static IReadOnlyList<Scenario> withWorkflows(CommandArguments arguments, IReadOnlyList<Scenario> scenarios, bool all)
    {
        string[] modelOptions = ["--replay", "--provider", "--model", "--address", "--key-variable", "--timeout", "--port"];

        if (arguments.Has("--live") || arguments.Has("--through-service") || modelOptions.Any(option => arguments.Value(option) is not null))
        {
            throw new UsageException(
                "A workflow calls no model and runs in this process, so the option --workflow goes with none of the options --live, --replay, "
                + "--provider, --model, --address, --key-variable, --timeout, --port and --through-service.");
        }

        var without = scenarios.Where(scenario => scenario.Workflow is null).ToList();

        if (all)
        {
            return without.Count < scenarios.Count
                ? [.. scenarios.Where(scenario => scenario.Workflow is not null)]
                : throw new EvaluationException("No scenario has a workflow.");
        }

        return without.Count == 0
            ? scenarios
            : throw new EvaluationException($"These scenarios have no workflow: {Texts.Quote(without.Select(scenario => scenario.Name))}.");
    }

    // A round records the scenarios that it is about, and later milestones add scenarios. With --all a directory of recordings therefore
    // stands for the scenarios that it has a recording of, and the others are named, so that a missing recording does not go unnoticed.
    private static IReadOnlyList<Scenario> withRecordings(IReadOnlyList<Scenario> scenarios, string recordings, TextWriter output)
    {
        var byRecording = scenarios.ToLookup(scenario => File.Exists(SimulatorModelSource.RecordingOf(recordings, scenario.Name)));

        if (!byRecording[true].Any())
        {
            throw new EvaluationException($"No scenario has a recording in '{recordings}'.");
        }

        if (byRecording[false].Any())
        {
            output.WriteLine($"Without a recording in '{recordings}', and so without a run: {Texts.Quote(byRecording[false].Select(scenario => scenario.Name))}.");
        }

        return [.. byRecording[true]];
    }

    private static Task<int> reportAsync(Invocation invocation, CancellationToken cancellationToken)
    {
        var (arguments, output, environment) = invocation;
        var directories = positionalsOf(arguments);

        if (directories.Count == 0)
        {
            throw new UsageException("The command needs the directory of the runs.");
        }

        var results = QualityReport.Read(directories.Select(directory => Path.GetFullPath(directory, environment.CurrentDirectory)));

        if (results.Count == 0)
        {
            throw new EvaluationException($"No result of a run was found in {Texts.Quote(directories)}.");
        }

        var report = QualityReport.Write(results);

        if (arguments.Value("--output") is { } named)
        {
            var file = Path.GetFullPath(named, environment.CurrentDirectory);

            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, report);
            output.WriteLine($"The report of {results.Count} run(s) was written to '{file}'.");
        }
        else
        {
            output.Write(report);
        }

        return Task.FromResult(Succeeded);
    }

    private static async Task<int> probeAsync(Invocation invocation, CancellationToken cancellationToken)
    {
        var arguments = invocation.Arguments;
        var provider = arguments.Required(0, "the name of a provider");
        ProviderProbe probe = new(
            provider,
            addressOf(arguments.Value("--address") ?? ProviderCatalog.AddressOf(provider)),
            timeoutOf(arguments, probeSeconds),
            invocation.Output);

        return await probe.RunAsync(arguments.Value("--model") ?? probeModel, keyOf(invocation), cancellationToken) ? Succeeded : NotPassed;
    }

    private static ScenarioCatalog catalogOf(Invocation invocation) =>
        ScenarioCatalog.Load(ScenarioCatalog.Locate(invocation.Arguments.Value(scenariosOption), invocation.Environment.CurrentDirectory));

    private static async Task<IModelSource> sourceOfAsync(Invocation invocation, string outputDirectory, CancellationToken cancellationToken)
    {
        var (arguments, output, environment) = invocation;
        var provider = arguments.Value("--provider") ?? ProviderCatalog.Default;
        var replay = arguments.Value("--replay");

        if (arguments.Has("--live"))
        {
            if (replay is not null || arguments.Value("--port") is not null)
            {
                throw new UsageException("The options --replay and --port belong to the provider simulator, and the option --live asks for the service of the provider.");
            }

            return new ServiceModelSource(
                provider,
                addressOf(arguments.Value("--address") ?? ProviderCatalog.AddressOf(provider)),
                keyOf(invocation) ?? string.Empty,
                arguments.Value("--model") ?? throw new UsageException("A run against the service of a provider needs the model of the option --model."),
                timeoutOf(arguments, serviceSeconds));
        }

        if (arguments.Value("--address") is not null || arguments.Value("--key-variable") is not null)
        {
            throw new UsageException("The options --address and --key-variable belong to the service of a provider, which the option --live asks for.");
        }

        var source = await SimulatorModelSource.StartAsync(
            new(
                provider,
                arguments.Value("--model") ?? simulatedModel,
                arguments.Number("--port") ?? 0,
                Path.Combine(outputDirectory, "simulator.db"),
                replay is null ? null : Path.GetFullPath(replay, environment.CurrentDirectory),
                timeoutOf(arguments, replay is null ? responderSeconds : serviceSeconds)),
            output,
            cancellationToken);

        if (replay is null)
        {
            // The simulator lies next to this program, so the commands can be copied as they are.
            var simulator = $"dotnet \"{typeof(SimulatorHost).Assembly.Location}\"";

            output.WriteLine("A responder answers the model calls of the agent. It reads the next request and answers it with these commands of the provider simulator:");
            output.WriteLine($"  {simulator} next --wait 600 --address {source.Address}");
            output.WriteLine($"  {simulator} answer <request> --file <file> --address {source.Address}");
            output.WriteLine("With --output <file> the first command writes the request to a file. A request is often longer than what a terminal shows.");
        }

        return source;
    }

    /// <returns>The key in the environment variable that the command names, or <see langword="null"/> when it names none.</returns>
    private static string? keyOf(Invocation invocation)
    {
        if (invocation.Arguments.Value("--key-variable") is not { } variable)
        {
            return null;
        }

        var key = invocation.Environment.Variables.GetValueOrDefault(variable, string.Empty);

        // The agent removes a secret from what it sends to the model and from what it records only when it knows that the value is one.
        return SecretRedactor.FromEnvironment([new(variable, key)]).Count == 1
            ? key
            : throw new EvaluationException(
                $"The environment variable '{variable}' does not hold a key that the agent would keep to itself: it is not set, its value has fewer than "
                + $"{SecretRedactor.MinSecretLength} characters, or its name does not contain a word such as KEY, TOKEN or SECRET.");
    }

    private static Uri addressOf(string text)
    {
        // The path of a call is appended to the address, which works only behind a slash.
        var named = text.EndsWith('/') ? text : text + "/";

        return Uri.TryCreate(named, UriKind.Absolute, out var address) && address.Scheme is "http" or "https"
            ? address
            : throw new UsageException($"'{text}' is not the address of a service.");
    }

    private static TimeSpan timeoutOf(CommandArguments arguments, int defaultSeconds) =>
        TimeSpan.FromSeconds(positive(arguments, "--timeout") ?? defaultSeconds);

    private static int? positive(CommandArguments arguments, string option) =>
        arguments.Number(option) is not < 1 and var number ? number : throw new UsageException($"The value of the option '{option}' is a number from 1.");

    private static List<string> positionalsOf(CommandArguments arguments)
    {
        List<string> values = [];

        while (arguments.Optional(values.Count) is { } value)
        {
            values.Add(value);
        }

        return values;
    }

    /// <summary>
    /// One call of a command.
    /// </summary>
    private sealed record Invocation(CommandArguments Arguments, TextWriter Output, EvaluationEnvironment Environment);

    /// <summary>
    /// A command: the options that it knows, and what it does.
    /// </summary>
    private sealed record Command(string[] ValueOptions, string[] FlagOptions, Func<Invocation, CancellationToken, Task<int>> RunAsync);
}
