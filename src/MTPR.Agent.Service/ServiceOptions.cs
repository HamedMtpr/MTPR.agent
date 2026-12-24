using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Hosting;

namespace MTPR.Agent.Service;

/// <summary>
/// How a service runs: where it listens, the settings of its runs, the provider that its runs call, and where it keeps its data.
/// </summary>
public sealed record ServiceOptions
{
    /// <summary>
    /// Gets the port on the loopback address; 0 lets the system choose a free one.
    /// </summary>
    public int Port { get; init; }

    /// <summary>
    /// Gets the configuration files of the runs, the most general one first.
    /// </summary>
    public IReadOnlyList<string> SettingsFiles { get; init; } = [];

    /// <summary>
    /// Gets the directory of the service: the settings and the provider that clients choose, and by default the audit logs.
    /// </summary>
    public required string DataDirectory { get; init; }

    /// <summary>
    /// Gets how long the start waits for another service that works with the data directory. A service that is asked to stop closes its sessions
    /// first, and the next one waits for it; a service that goes on working keeps the directory, and the start fails.
    /// </summary>
    public TimeSpan DirectoryTimeout { get; init; } = TimeSpan.FromSeconds(20);

    /// <summary>
    /// Gets the provider of the agent whose service the runs call. A service that is started without a provider, an address and a key
    /// calls the provider that a client chose before, and <see cref="ProviderCatalog.Default"/> when no client chose one.
    /// </summary>
    public string? Provider { get; init; }

    /// <summary>
    /// Gets the address of the service of the provider, or of the provider simulator that stands in for it; the address of the provider
    /// itself when omitted.
    /// </summary>
    public Uri? Address { get; init; }

    /// <summary>
    /// Gets the key of the service of the provider; empty for a service that needs none.
    /// </summary>
    public string Key { get; init; } = string.Empty;

    /// <summary>
    /// Gets how long one call of the model may take.
    /// </summary>
    public TimeSpan ModelTimeout { get; init; } = TimeSpan.FromMinutes(10);

    /// <summary>
    /// Gets how long the one call may take with which the service checks the connection to the provider.
    /// </summary>
    public TimeSpan CheckTimeout { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Gets the environment variables that the runs read: they set single settings, and they hold the secrets.
    /// </summary>
    public IReadOnlyDictionary<string, string> Environment { get; init; } = new Dictionary<string, string>();

    /// <summary>
    /// Gets how long a request for approval waits for an answer.
    /// </summary>
    public TimeSpan ApprovalTimeout { get; init; } = SessionHostOptions.DefaultApprovalTimeout;

    /// <summary>
    /// Gets the file in which the service leaves its handshake for a client that did not start it; none when omitted.
    /// </summary>
    public string? EndpointFile { get; init; }

    /// <summary>
    /// Gets the clock.
    /// </summary>
    public TimeProvider TimeProvider { get; init; } = TimeProvider.System;

    /// <summary>
    /// Gets what creates the model of a run in place of the provider; a test answers the runs with it.
    /// </summary>
    public Func<ILanguageModel>? Models { get; init; }
}
