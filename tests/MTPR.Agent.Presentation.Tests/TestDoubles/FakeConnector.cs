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

    public Task<ServiceConnection> ConnectAsync(CancellationToken cancellationToken) => Task.FromResult(Connections.Dequeue()());
}
