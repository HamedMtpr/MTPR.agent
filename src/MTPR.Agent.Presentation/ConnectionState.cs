namespace MTPR.Agent.Presentation;

/// <summary>
/// The state of the connection of the application to the agent service.
/// </summary>
public enum ConnectionState
{
    /// <summary>The application looks for a service, or starts one.</summary>
    Connecting,

    /// <summary>The application works with a service.</summary>
    Connected,

    /// <summary>No service could be found or started, or the service cannot be reached any more.</summary>
    Failed,

    /// <summary>The application leaves the service and closes. Nothing can be started or opened any more.</summary>
    Closing,
}
