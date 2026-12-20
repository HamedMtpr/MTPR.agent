using System.Buffers.Text;
using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using MTPR.Agent.Client;
using MTPR.Agent.Hosting;
using MTPR.Agent.Service.Protocol;
using MTPR.Agent.Service.Settings;

namespace MTPR.Agent.Service;

/// <summary>
/// The agent service: the session host behind the protocol, on the loopback address and a port that is chosen at its start,
/// with a secret that is created at its start. The sessions live in the service, so a client that was closed finds its run again.
/// The service runs in a process of its own, and an application can run it inside its own process as well, as the evaluation runner does.
/// </summary>
public sealed class ServiceHost : IAsyncDisposable
{
    // A client that reads no more events when the service stops is cut off after this time.
    private static readonly TimeSpan patience = TimeSpan.FromSeconds(5);

    private readonly WebApplication application;
    private readonly SessionHost sessions;
    private readonly ProviderStore providers;
    private readonly TaskCompletionSource stopRequested = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private string? endpointFile;
    private int disposed;

    private ServiceHost(
        WebApplication application,
        SessionHost sessions,
        ProviderStore providers,
        ServiceOptions options,
        SettingsStore settings,
        string secret)
    {
        this.application = application;
        this.sessions = sessions;
        this.providers = providers;

        var models = options.Models ?? providers.CreateModel;
        ServiceDescription description = new(
            typeof(ServiceHost).Assembly.GetName().Version!.ToString(),
            options.ApprovalTimeout == Timeout.InfiniteTimeSpan ? null : options.ApprovalTimeout.TotalSeconds);
        ConnectionCheck check = new(providers, settings, models, options.CheckTimeout, options.TimeProvider);
        RequestRouter router = new(sessions, settings, providers, check, description, models, secret, () => stopRequested.TrySetResult());

        application.Run(router.HandleAsync);
    }

    /// <summary>
    /// Gets the version of the protocol, the address and the secret, for the client that started the service.
    /// </summary>
    public ServiceHandshake Handshake { get; private set; } = null!;

    /// <summary>
    /// Gets a task that completes when a client asks the service to stop.
    /// </summary>
    public Task StopRequested => stopRequested.Task;

    /// <summary>
    /// Starts a service.
    /// </summary>
    /// <param name="options">How the service runs.</param>
    /// <param name="cancellationToken">Cancels the start.</param>
    /// <returns>The service, which the caller disposes to stop it.</returns>
    /// <exception cref="ServiceException">The service cannot use its data directory, or it cannot listen on its port.</exception>
    /// <exception cref="HostingException">The options name a provider that the agent does not have.</exception>
    public static async Task<ServiceHost> StartAsync(ServiceOptions options, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(options);

        ProviderStore providers;
        SettingsStore settings;

        try
        {
            Directory.CreateDirectory(options.DataDirectory);
            providers = new(options);
            settings = new(options.SettingsFiles, options.DataDirectory, () => providers.Environment);
        }
        catch (IOException exception)
        {
            throw new ServiceException($"The data directory '{options.DataDirectory}' of the agent service cannot be used. {exception.Message}", exception);
        }

        var secret = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));

        // The builder reads no settings file and no environment variable, so nothing but the options decides where the service listens.
        var builder = WebApplication.CreateEmptyBuilder(new());

        builder.WebHost.UseKestrelCore().ConfigureKestrel(kestrel =>
        {
            kestrel.Listen(IPAddress.Loopback, options.Port);
            kestrel.AddServerHeader = false;
        });

        ServiceHost host = new(
            builder.Build(),
            new(new() { ApprovalTimeout = options.ApprovalTimeout, TimeProvider = options.TimeProvider }),
            providers,
            options,
            settings,
            secret);

        try
        {
            await host.application.StartAsync(cancellationToken);
        }
        catch (IOException exception)
        {
            await host.DisposeAsync();

            throw new ServiceException(
                string.Create(CultureInfo.InvariantCulture, $"The agent service cannot listen on the port {options.Port}. {exception.Message}"),
                exception);
        }

        host.Handshake = new(ServiceProtocol.Version, new(new Uri(host.application.Urls.Single()), "/"), secret);

        if (options.EndpointFile is { } file)
        {
            // The service removes the file when it stops, as long as no other service wrote its own handshake into it in the meantime.
            EndpointFile.Write(file, host.Handshake);
            host.endpointFile = file;
        }

        return host;
    }

    /// <summary>
    /// Stops the service: every session is closed and its run ends as cancelled, the clients that follow the events get that end,
    /// and then the connections end.
    /// </summary>
    /// <returns>A task that completes when the service stopped.</returns>
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref disposed, 1) == 1)
        {
            return;
        }

        await sessions.DisposeAsync();

        using (CancellationTokenSource waiting = new(patience))
        {
            await application.StopAsync(waiting.Token);
        }

        await application.DisposeAsync();

        if (endpointFile is { } file)
        {
            EndpointFile.Delete(file, Handshake);
        }

        providers.Dispose();
    }
}
