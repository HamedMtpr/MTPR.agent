using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using MTPR.Agent.ProviderSimulator.Hosting;
using MTPR.Agent.ProviderSimulator.Store;

namespace MTPR.Agent.ProviderSimulator;

/// <summary>
/// A running provider simulator. It listens on the local machine, answers the requests of the providers of the agent in their formats,
/// and keeps every request and its answer in its database. A test or a tool starts one, gives a provider of the agent its address,
/// and disposes it at the end.
/// </summary>
public sealed class SimulatorHost : IAsyncDisposable
{
    private readonly WebApplication application;
    private readonly ExchangeStore store;
    private readonly ExchangeDesk desk;
    private readonly CancellationTokenSource stopping;
    private int disposed;

    private SimulatorHost(WebApplication application, ExchangeStore store, ExchangeDesk desk, CancellationTokenSource stopping, Uri address)
    {
        this.application = application;
        this.store = store;
        this.desk = desk;
        this.stopping = stopping;
        Address = address;
    }

    /// <summary>
    /// Gets the address that the simulator listens on, for example <c>http://127.0.0.1:8113/</c>.
    /// </summary>
    public Uri Address { get; }

    /// <summary>
    /// Gets the full path of the database file.
    /// </summary>
    public string DatabasePath => store.DatabasePath;

    /// <summary>
    /// Gets the name of the run that new requests are recorded in.
    /// </summary>
    public string Run => desk.CurrentRun.Name;

    /// <summary>
    /// Starts a simulator.
    /// </summary>
    /// <param name="options">The settings.</param>
    /// <param name="cancellationToken">Cancels the start.</param>
    /// <returns>The running simulator.</returns>
    /// <exception cref="SimulatorException">
    /// A setting cannot be used, another simulator uses the database, the port is taken, or the name of the run cannot be used.
    /// </exception>
    public static async Task<SimulatorHost> StartAsync(SimulatorOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();

        // The requests are answered side by side, and each of them writes what happens to it.
        options = options with { Output = TextWriter.Synchronized(options.Output) };

        ExchangeStore store = new(options.DatabasePath);

        // The builder reads no settings file and no environment variable, so nothing but the options decides where the simulator listens.
        var builder = WebApplication.CreateEmptyBuilder(new());

        builder.WebHost.UseKestrelCore().ConfigureKestrel(kestrel =>
        {
            kestrel.Listen(IPAddress.Loopback, options.Port);
            kestrel.AddServerHeader = false;
        });

        var application = builder.Build();
        CancellationTokenSource stopping = new();

        try
        {
            ExchangeDesk desk = new(store, options);
            RequestRouter router = new(
                new(desk, new(options), options.Output, stopping.Token),
                new(desk, stopping.Token));

            application.Run(router.HandleAsync);
            await listenAsync(application, options.Port, cancellationToken);

            Uri address = new(application.Urls.Single());

            EndpointFile.Write(EndpointFile.PathFor(store.DatabasePath), address);
            options.Output.WriteLine($"The provider simulator listens on {address} and keeps its exchanges in '{store.DatabasePath}'.");

            return new(application, store, desk, stopping, address);
        }
        catch
        {
            await application.DisposeAsync();
            stopping.Dispose();
            store.Dispose();

            throw;
        }
    }

    /// <summary>
    /// Gets the base address that a provider of the agent is given instead of the address of its service.
    /// </summary>
    /// <param name="profile">The provider.</param>
    /// <returns>The address, for example <c>http://127.0.0.1:8113/openai/v1/</c>.</returns>
    public string UrlOf(ProviderProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);

        return new Uri(Address, profile.BasePath).ToString();
    }

    /// <summary>
    /// Creates a client for the control interface of this simulator.
    /// </summary>
    /// <returns>The client, which the caller disposes.</returns>
    public SimulatorClient CreateClient() => new(Address);

    /// <summary>
    /// Stops the simulator. A request that still waits for an answer loses its connection.
    /// </summary>
    /// <returns>A task that completes when the simulator stopped and its database is closed.</returns>
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref disposed, 1) == 1)
        {
            return;
        }

        await stopping.CancelAsync();
        await application.StopAsync();
        await application.DisposeAsync();

        // The address goes before the database is given up, so that the next simulator on this database does not lose its own.
        EndpointFile.Delete(EndpointFile.PathFor(store.DatabasePath));
        store.Dispose();
        stopping.Dispose();
    }

    private static async Task listenAsync(WebApplication application, int port, CancellationToken cancellationToken)
    {
        try
        {
            await application.StartAsync(cancellationToken);
        }
        catch (IOException exception)
        {
            throw new SimulatorException(SimulatorProblem.Conflict, $"The simulator cannot listen on the port {port}. {exception.Message}", exception);
        }
    }
}
