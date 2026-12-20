using MTPR.Agent.Client;

namespace MTPR.Agent.Presentation.Services;

/// <summary>
/// The connection of the application to an agent service: to a service that the application started for itself, which it stops when it is
/// done, or to a service that ran already, which it leaves running.
/// </summary>
public sealed class ServiceConnection : IAsyncDisposable
{
    private readonly Func<ValueTask> stop;

    /// <summary>
    /// Initializes a connection.
    /// </summary>
    /// <param name="client">The client of the service.</param>
    /// <param name="started">Whether the application started the service.</param>
    /// <param name="ended">Completes when the service ended; never for a service that the application did not start.</param>
    /// <param name="stop">Stops the service that the application started; does nothing for a service that ran already.</param>
    public ServiceConnection(AgentServiceClient client, bool started, Task ended, Func<ValueTask> stop)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(ended);
        ArgumentNullException.ThrowIfNull(stop);

        Client = client;
        Started = started;
        Ended = ended;
        this.stop = stop;
    }

    /// <summary>
    /// Gets the client of the service.
    /// </summary>
    public AgentServiceClient Client { get; }

    /// <summary>
    /// Gets a value indicating whether the application started the service, and stops it when it is done.
    /// </summary>
    public bool Started { get; }

    /// <summary>
    /// Gets a task that completes when the service that the application started ended, also when nobody asked it to stop.
    /// </summary>
    public Task Ended { get; }

    /// <summary>
    /// Creates the connection to a service that the application started.
    /// </summary>
    /// <param name="process">The process of the service.</param>
    /// <param name="clientName">The name of the application, which the audit log of the service records.</param>
    /// <returns>The connection.</returns>
    public static ServiceConnection ToStarted(AgentServiceProcess process, string clientName)
    {
        ArgumentNullException.ThrowIfNull(process);

        return new(new(process.Handshake, clientName), started: true, process.Exited, process.DisposeAsync);
    }

    /// <summary>
    /// Creates the connection to a service that ran already.
    /// </summary>
    /// <param name="client">The client of the service.</param>
    /// <returns>The connection.</returns>
    public static ServiceConnection ToRunning(AgentServiceClient client) =>
        new(client, started: false, new TaskCompletionSource().Task, () => ValueTask.CompletedTask);

    /// <summary>
    /// Leaves the service: a service that the application started is stopped, which closes its sessions and ends their runs as cancelled.
    /// </summary>
    /// <returns>A task that completes when the service stopped.</returns>
    public async ValueTask DisposeAsync()
    {
        await stop();
        Client.Dispose();
    }
}
