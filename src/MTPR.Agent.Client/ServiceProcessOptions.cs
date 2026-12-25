namespace MTPR.Agent.Client;

/// <summary>
/// How a client starts an agent service as a process of its own: the program, its options, and how long the client waits for it.
/// </summary>
public sealed record ServiceProcessOptions
{
    private const string library = ".dll";

    /// <summary>
    /// Gets the program that is started: the agent service, or <c>dotnet</c> with the library of the service as its first argument.
    /// </summary>
    public required string FileName { get; init; }

    /// <summary>
    /// Gets the arguments of the program: the options of the service, such as <c>--data</c> and its directory.
    /// </summary>
    public IReadOnlyList<string> Arguments { get; init; } = [];

    /// <summary>
    /// Gets the environment variables that the service gets in addition to those of the client, such as the variable that holds a key.
    /// </summary>
    public IReadOnlyDictionary<string, string> Environment { get; init; } = new Dictionary<string, string>();

    /// <summary>
    /// Gets the name under which the client asks the service to stop.
    /// </summary>
    public string ClientName { get; init; } = "client";

    /// <summary>
    /// Gets how long the client waits for the handshake of the service before it gives up and ends the process.
    /// </summary>
    public TimeSpan StartTimeout { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Gets how long the client waits for the service to stop after it was asked to, before it ends the process.
    /// </summary>
    public TimeSpan StopTimeout { get; init; } = TimeSpan.FromSeconds(15);

    /// <summary>
    /// Creates the options for a service on the disk. A library is started with <c>dotnet</c>, and a program by itself.
    /// </summary>
    /// <param name="service">The path of the service: its program, or its library <c>MTPR.Agent.Service.dll</c>.</param>
    /// <param name="arguments">The options of the service.</param>
    /// <returns>The options.</returns>
    public static ServiceProcessOptions For(string service, params IEnumerable<string> arguments)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(service);
        ArgumentNullException.ThrowIfNull(arguments);

        return service.EndsWith(library, StringComparison.OrdinalIgnoreCase)
            ? new() { FileName = "dotnet", Arguments = [service, .. arguments] }
            : new() { FileName = service, Arguments = [.. arguments] };
    }
}
