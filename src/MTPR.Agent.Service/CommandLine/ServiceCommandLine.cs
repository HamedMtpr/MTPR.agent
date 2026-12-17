using System.Globalization;
using MTPR.Agent.Core.Security;
using MTPR.Agent.Hosting;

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
          --data <directory>             Where the service keeps the settings that clients change and the audit logs
          --provider <name>              The provider whose service the runs call: gapgpt, openai, openai-compatible, local, anthropic or google
          --address <address>            The address of the service of the provider, or of the provider simulator that stands in for it
          --key-variable <variable>      The environment variable that holds the key of the service of the provider
          --timeout <seconds>            How long one call of the model may take; 600 by default
          --approval-timeout <seconds>   How long a request for approval waits for an answer, or none to wait until its run stops; 600 by default
          --endpoint-file <file>         Where the handshake is left for a client that did not start the service, in a file that only the user
                                         can read; none to leave it nowhere. By default endpoint.json in the application data of the user
          --help                         Shows this text

        """;

    private static readonly string[] options =
        ["--port", "--data", "--provider", "--address", "--key-variable", "--timeout", "--approval-timeout", "--endpoint-file"];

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

        try
        {
            parsed = parse(arguments, environment);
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

        await using (host)
        {
            output.WriteLine(host.Handshake.ToJson());

            try
            {
                await host.StopRequested.WaitAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                // The process was asked to stop. The service closes its sessions before the process ends.
            }
        }

        return Succeeded;
    }

    private static ServiceOptions parse(string[] arguments, ServiceEnvironment environment)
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

        var provider = named.GetValueOrDefault("--provider", ProviderCatalog.Default);

        if (!ProviderCatalog.Names.Contains(provider, StringComparer.Ordinal))
        {
            throw new UsageException($"The provider '{provider}' is not known. The providers are {string.Join(", ", ProviderCatalog.Names)}.");
        }

        return new()
        {
            Port = portOf(named.GetValueOrDefault("--port", "0")),
            SettingsFiles = settings,
            DataDirectory = fullPath(named.GetValueOrDefault("--data", environment.DataDirectory), environment),
            Provider = provider,
            Address = addressOf(named.GetValueOrDefault("--address", ProviderCatalog.AddressOf(provider))),
            Key = keyOf(named.GetValueOrDefault("--key-variable"), environment),
            ModelTimeout = secondsOf("--timeout", named.GetValueOrDefault("--timeout", "600")),
            ApprovalTimeout = approvalTimeoutOf(named.GetValueOrDefault("--approval-timeout", "600")),
            EndpointFile = endpointOf(named.GetValueOrDefault("--endpoint-file", environment.EndpointFile), environment),
            Environment = environment.Variables,
            TimeProvider = environment.TimeProvider,
        };
    }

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

    private static Uri addressOf(string text)
    {
        // The path of a call is appended to the address, which works only behind a slash.
        var named = text.EndsWith('/') ? text : text + "/";

        return Uri.TryCreate(named, UriKind.Absolute, out var address) && address.Scheme is "http" or "https"
            ? address
            : throw new UsageException($"The address '{text}' is no address of a service on HTTP or HTTPS.");
    }

    private static string keyOf(string? variable, ServiceEnvironment environment)
    {
        if (variable is null)
        {
            return string.Empty;
        }

        var key = environment.Variables.GetValueOrDefault(variable, string.Empty);

        // The agent removes a secret from what it sends to the model and from what it records only when it knows that the value is one.
        return SecretRedactor.FromEnvironment([new(variable, key)]).Count == 1
            ? key
            : throw new UsageException(
                $"The environment variable '{variable}' does not hold a key that the agent would keep to itself: it is not set, its value has fewer than "
                + $"{SecretRedactor.MinSecretLength} characters, or its name does not contain a word such as KEY, TOKEN or SECRET.");
    }
}
