using System.Diagnostics;
using System.Globalization;
using MTPR.Agent.Hosting;
using MTPR.Agent.Service.Settings;

namespace MTPR.Agent.Service.CommandLine;

/// <summary>
/// Starts the service with its options, writes its handshake as the first line of the output, and runs it until a client asks it
/// to stop or the process is asked to stop.
/// </summary>
internal static class ServiceCommandLine
{
    /// <summary>
    /// The service ran and stopped.
    /// </summary>
    public const int Succeeded = 0;

    /// <summary>
    /// The service could not start.
    /// </summary>
    public const int Failed = 1;

    /// <summary>
    /// The options cannot be understood.
    /// </summary>
    public const int Misused = 2;

    private const string usage = """
        Usage: MTPR.Agent.Service [options]

        Runs the agent as a service on the local machine. The first line of the output is the handshake for the client that started
        the service: the version of the protocol, the address and the secret, as JSON.

        Options:
          --port <port>                  The port on 127.0.0.1; 0, the default, lets the system choose a free one
          --settings <file>              A configuration file of the agent; repeat it for several, the most general one first
          --data <directory>             Where the service keeps the settings and the provider that clients choose, and the audit logs.
                                         One service at a time works with a directory: a second one waits 20 seconds for the first one
                                         to stop, and then does not start
          --provider <name>              The provider whose service the runs call: gapgpt, openai, openai-compatible, local, anthropic or google
          --address <address>            The address of the service of the provider, or of the provider simulator that stands in for it
          --key-variable <variable>      The environment variable that holds the key of the service of the provider
                                         Without these three options the service calls the provider that a client chose before, and gapgpt
                                         when no client chose one. A client can choose another provider while the service runs
          --timeout <seconds>            How long one call of the model may take; 600 by default
          --approval-timeout <seconds>   How long a request for approval waits for an answer, or none to wait until its run stops; 600 by default
          --endpoint-file <file>         Where the handshake is left for a client that did not start the service, in a file that only the user
                                         can read; none to leave it nowhere. By default endpoint.json in the application data of the user
          --client-process <id>          The process of the client that started the service. The service stops when that process ends,
                                         also when it ends without asking the service to stop
          --help                         Shows this text

        """;

    private static readonly string[] options =
        ["--port", "--data", "--provider", "--address", "--key-variable", "--timeout", "--approval-timeout", "--endpoint-file", "--client-process"];

    /// <summary>
    /// Runs the service.
    /// </summary>
    /// <param name="arguments">The options.</param>
    /// <param name="output">Receives the handshake.</param>
    /// <param name="error">Receives what went wrong.</param>
    /// <param name="environment">What the service takes from its process.</param>
    /// <param name="cancellationToken">Stops the service when the process is asked to stop.</param>
    /// <returns>The exit code.</returns>
    public static async Task<int> RunAsync(
        string[] arguments,
        TextWriter output,
        TextWriter error,
        ServiceEnvironment environment,
        CancellationToken cancellationToken)
    {
        if (arguments is ["--help"])
        {
            output.Write(usage);

            return Succeeded;
        }

        ServiceOptions parsed;
        int? client;

        try
        {
            (parsed, client) = parse(arguments, environment);
        }
        catch (UsageException exception)
        {
            error.WriteLine(exception.Message);
            error.Write(usage);

            return Misused;
        }

        ServiceHost host;

        try
        {
            host = await ServiceHost.StartAsync(parsed, cancellationToken);
        }
        catch (ServiceException exception)
        {
            error.WriteLine(exception.Message);

            return Failed;
        }
        catch (OperationCanceledException)
        {
            // The process was asked to stop while the service still waited for another one that works with its data directory.
            return Succeeded;
        }

        await using (host)
        {
            output.WriteLine(host.Handshake.ToJson());

            // A service that a client started for itself has nobody to work for once that client is gone, however it ended.
            var clientEnded = client is { } process ? endOfAsync(process) : new TaskCompletionSource().Task;

            try
            {
                await Task.WhenAny(host.StopRequested, clientEnded).WaitAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                // The process was asked to stop. The service closes its sessions before the process ends.
            }
        }

        return Succeeded;
    }

    /// <returns>A task that completes when the process ended, and at once for a process that is not there any more.</returns>
    private static async Task endOfAsync(int id)
    {
        Process process;

        try
        {
            process = Process.GetProcessById(id);
        }
        catch (ArgumentException)
        {
            // The client ended before the service looked for it.
            return;
        }

        using (process)
        {
            await process.WaitForExitAsync(CancellationToken.None);
        }
    }

    private static (ServiceOptions Options, int? Client) parse(string[] arguments, ServiceEnvironment environment)
    {
        Dictionary<string, string> named = new(StringComparer.Ordinal);
        List<string> settings = [];

        for (var index = 0; index < arguments.Length; index += 2)
        {
            var name = arguments[index];

            if (index + 1 == arguments.Length)
            {
                throw new UsageException($"The option {name} needs a value.");
            }

            var value = arguments[index + 1];

            if (name == "--settings")
            {
                settings.Add(existingFile(fullPath(value, environment)));
            }
            else if (!options.Contains(name, StringComparer.Ordinal))
            {
                throw new UsageException($"The option {name} is not known.");
            }
            else if (!named.TryAdd(name, value))
            {
                throw new UsageException($"The option {name} is given twice.");
            }
        }

        var provider = named.GetValueOrDefault("--provider");

        if (provider is not null && !ProviderCatalog.Names.Contains(provider, StringComparer.Ordinal))
        {
            throw new UsageException($"The provider '{provider}' is not known. The providers are {string.Join(", ", ProviderCatalog.Names)}.");
        }

        ServiceOptions parsed = new()
        {
            Port = portOf(named.GetValueOrDefault("--port", "0")),
            SettingsFiles = settings,
            DataDirectory = fullPath(named.GetValueOrDefault("--data", environment.DataDirectory), environment),
            Provider = provider,
            Address = named.GetValueOrDefault("--address") is { } address ? addressOf(address) : null,
            Key = keyOf(named.GetValueOrDefault("--key-variable"), environment),
            ModelTimeout = secondsOf("--timeout", named.GetValueOrDefault("--timeout", "600")),
            ApprovalTimeout = approvalTimeoutOf(named.GetValueOrDefault("--approval-timeout", "600")),
            EndpointFile = endpointOf(named.GetValueOrDefault("--endpoint-file", environment.EndpointFile), environment),
            Environment = environment.Variables,
            TimeProvider = environment.TimeProvider,
        };

        return (parsed, named.GetValueOrDefault("--client-process") is { } client ? processOf(client) : null);
    }

    private static int processOf(string text) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var id) && id > 0
            ? id
            : throw new UsageException($"The process '{text}' of the client is no identifier of a process.");

    private static string fullPath(string path, ServiceEnvironment environment) => Path.GetFullPath(path, environment.CurrentDirectory);

    private static string? endpointOf(string value, ServiceEnvironment environment) => value == "none" ? null : fullPath(value, environment);

    private static TimeSpan approvalTimeoutOf(string value) => value == "none" ? Timeout.InfiniteTimeSpan : secondsOf("--approval-timeout", value);

    private static string existingFile(string path) =>
        File.Exists(path) ? path : throw new UsageException($"The configuration file '{path}' does not exist.");

    private static int portOf(string text) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var port) && port <= ushort.MaxValue
            ? port
            : throw new UsageException($"The port '{text}' is no number from 0 to {ushort.MaxValue}.");

    private static TimeSpan secondsOf(string option, string text) =>
        double.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var seconds) && seconds > 0
            ? TimeSpan.FromSeconds(seconds)
            : throw new UsageException($"The option {option} takes a number of seconds above 0, not '{text}'.");

    private static Uri addressOf(string text) => ProviderAddress.Parse(text) ?? throw new UsageException(ProviderAddress.ProblemOf(text));

    private static string keyOf(string? variable, ServiceEnvironment environment)
    {
        if (variable is null)
        {
            return string.Empty;
        }

        return ProviderKey.InVariable(variable, environment.Variables) ?? throw new UsageException(ProviderKey.ProblemOfVariable(variable));
    }
}
