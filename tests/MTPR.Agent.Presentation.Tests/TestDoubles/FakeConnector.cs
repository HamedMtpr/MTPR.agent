using MTPR.Agent.Presentation.Services;

namespace MTPR.Agent.Presentation.Tests.TestDoubles;

/// <summary>
/// Connects the application to the services that the test gives it, one for each time that the application connects.
/// </summary>
public sealed class FakeConnector : IServiceConnector
{
    /// <summary>
    /// Gets what the next connections give: a connection, or the failure of a service that cannot be found.
    /// </summary>
    public Queue<Func<ServiceConnection>> Connections { get; } = new();

    /// <summary>
    /// Gets or sets what the application waits for before it finds a service.
    /// </summary>
    public Task Search { get; set; } = Task.CompletedTask;

    public async Task<ServiceConnection> ConnectAsync(CancellationToken cancellationToken)
    {
        await Search;

        return Connections.Dequeue()();
    }
}
