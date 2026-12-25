using MTPR.Agent.Client;

namespace MTPR.Agent.Presentation.Services;

/// <summary>
/// Finds the agent service for the application.
/// </summary>
public interface IServiceConnector
{
    /// <summary>
    /// Connects to the agent service.
    /// </summary>
    /// <param name="cancellationToken">Cancels the connecting.</param>
    /// <returns>The connection, which the caller disposes when it is done with the service.</returns>
    /// <exception cref="AgentServiceException">No service runs, and none can be started.</exception>
    Task<ServiceConnection> ConnectAsync(CancellationToken cancellationToken);
}
