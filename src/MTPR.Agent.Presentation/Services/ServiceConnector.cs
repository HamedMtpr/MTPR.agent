using System.Globalization;
using MTPR.Agent.Client;

namespace MTPR.Agent.Presentation.Services;

/// <summary>
/// Finds the agent service for the application. A service that runs for the user already is used as it is, and without one the application
/// starts a service of its own. Applications that look for the service at the same moment take turns: the first one starts the service,
/// and the next one finds it running. So two applications never work on the settings and the sessions of the user with two services.
/// </summary>
/// <param name="options">Where a running service left its handshake, and how the application starts its own.</param>
public sealed class ServiceConnector(ServiceConnectorOptions options) : IServiceConnector
{
    /// <summary>
    /// The environment variable that names the program of the agent service, in place of the one next to the application.
    /// Its name does not start as the variables that set the settings of the agent do, which the service would take for a setting.
    /// </summary>
    public const string ProgramVariable = "MTPR_DESKTOP_SERVICE";

    /// <summary>
    /// The directory next to the application in which the service lies.
    /// </summary>
    public const string ProgramDirectory = "service";

    private const string programName = "MTPR.Agent.Service";
    private const string endpointOption = "--endpoint-file";
    private const string clientOption = "--client-process";
    private const string noEndpoint = "none";

    /// <summary>
    /// Finds the program of the agent service: the one that the environment names, or the one that lies next to the application.
    /// The options of the application are the options of the service that it starts, such as <c>--data</c> and <c>--endpoint-file</c>,
    /// and the service is told the process of the application, so that it stops when the application ends.
    /// </summary>
    /// <param name="applicationDirectory">The directory of the application.</param>
    /// <param name="environment">The environment variables of the application.</param>
    /// <param name="arguments">The options of the application.</param>
    /// <returns>The options of a connector that starts that program, or that says where it was looked for when it was not found.</returns>
    public static ServiceConnectorOptions Locate(string applicationDirectory, IReadOnlyDictionary<string, string> environment, IReadOnlyList<string> arguments)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(applicationDirectory);
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(arguments);

        var directory = Path.Combine(applicationDirectory, ProgramDirectory);

        // The service is published as a program of its system, or as a library that dotnet starts.
        string[] candidates = [Path.Combine(directory, programName + ".exe"), Path.Combine(directory, programName), Path.Combine(directory, programName + ".dll")];
        var program = environment.GetValueOrDefault(ProgramVariable) is { Length: > 0 } named ? named : candidates.FirstOrDefault(File.Exists);

        // A service that runs already is looked for where the service of the application would leave its own handshake.
        // An application whose service leaves none looks for no other service, and works with its own alone.
        var option = arguments.ToList().IndexOf(endpointOption);
        var endpoint = option >= 0 && option + 1 < arguments.Count ? arguments[option + 1] : EndpointFile.DefaultPath;

        // The service stops when the application ends, also when the application ends without a chance to stop it.
        string[] options = [.. arguments, clientOption, Environment.ProcessId.ToString(CultureInfo.InvariantCulture)];

        return new()
        {
            Process = program is null ? null : ServiceProcessOptions.For(program, options),
            EndpointFile = endpoint == noEndpoint ? null : Path.GetFullPath(endpoint),
            SearchedAt = directory,
        };
    }

    /// <inheritdoc />
    public Task<ServiceConnection> ConnectAsync(CancellationToken cancellationToken) =>
        // Finding a service reads a file, and starting one starts a program, which can take seconds on a slow disk.
        // The user interface that waits for the service does not stand still meanwhile.
        Task.Run(() => connectAsync(cancellationToken), cancellationToken);

    private async Task<ServiceConnection> connectAsync(CancellationToken cancellationToken)
    {
        // An application that looks for no running service works with its own service alone, so nobody has to wait for it.
        if (options.EndpointFile is not { } file)
        {
            return await startAsync(cancellationToken);
        }

        try
        {
            // The turn lasts until the service that the application started has left its handshake in the endpoint file,
            // which the service does before its start counts as done.
            using var turn = await EndpointFile.TakeTurnAsync(file, options.TurnTimeout, cancellationToken);

            return await attachAsync(file, cancellationToken) is { } running
                ? ServiceConnection.ToRunning(running)
                : await startAsync(cancellationToken);
        }
        catch (TimeoutException exception)
        {
            throw new AgentServiceException("Another application still looks for the agent service, or starts it. Connect again when it is done.", exception);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new AgentServiceException($"The application cannot look for a running agent service. {exception.Message}", exception);
        }
    }

    private async Task<ServiceConnection> startAsync(CancellationToken cancellationToken)
    {
        if (options.Process is not { } start)
        {
            throw new AgentServiceException(
                $"No agent service runs, and the program of the agent service was not found in '{options.SearchedAt}'. "
                + $"Name the program in the environment variable {ProgramVariable}.");
        }

        return ServiceConnection.ToStarted(await AgentServiceProcess.StartAsync(start with { ClientName = options.ClientName }, cancellationToken), options.ClientName);
    }

    /// <returns>The client of a service that runs already and answers, or <see langword="null"/> when there is none.</returns>
    private async Task<AgentServiceClient?> attachAsync(string file, CancellationToken cancellationToken)
    {
        ServiceHandshake? handshake;

        try
        {
            handshake = EndpointFile.Read(file);
        }
        catch (FormatException)
        {
            // The file holds no handshake of this version of the protocol. The service of the application writes its own into it.
            return null;
        }

        if (handshake is null)
        {
            return null;
        }

        AgentServiceClient client = new(handshake, options.ClientName);

        using var waiting = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        waiting.CancelAfter(options.AttachTimeout);

        try
        {
            await client.GetServiceAsync(waiting.Token);

            return client;
        }
        catch (AgentServiceException)
        {
            // A service that was ended without a chance to stop left its file behind, and nobody answers at its address,
            // or another program does, which does not know the secret.
            client.Dispose();

            return null;
        }
        catch (OperationCanceledException)
        {
            client.Dispose();
            cancellationToken.ThrowIfCancellationRequested();

            // Somebody listens at the address and does not answer, which a service of the agent would.
            return null;
        }
    }
}
