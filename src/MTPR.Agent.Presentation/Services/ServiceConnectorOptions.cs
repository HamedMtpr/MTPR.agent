using MTPR.Agent.Client;

namespace MTPR.Agent.Presentation.Services;

/// <summary>
/// How the application finds its agent service.
/// </summary>
public sealed record ServiceConnectorOptions
{
    /// <summary>
    /// Gets the name of the application, which the audit log of the service records with the runs that it starts and the answers that it gives.
    /// </summary>
    public string ClientName { get; init; } = "desktop";

    /// <summary>
    /// Gets the file in which a service that runs already left its handshake; <see langword="null"/> when the application looks for no
    /// running service and always starts one of its own.
    /// </summary>
    public string? EndpointFile { get; init; } = Client.EndpointFile.DefaultPath;

    /// <summary>
    /// Gets how long the application waits for the answer of a service that left its handshake, before it starts a service of its own.
    /// </summary>
    public TimeSpan AttachTimeout { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Gets how long the application waits for another application that looks for the service at the same moment, which can be starting it.
    /// </summary>
    public TimeSpan TurnTimeout { get; init; } = TimeSpan.FromSeconds(60);

    /// <summary>
    /// Gets how the application starts a service of its own; <see langword="null"/> when the program of the service was not found.
    /// </summary>
    public ServiceProcessOptions? Process { get; init; }

    /// <summary>
    /// Gets where the program of the service was looked for, for the message when it was not found.
    /// </summary>
    public string SearchedAt { get; init; } = string.Empty;
}
