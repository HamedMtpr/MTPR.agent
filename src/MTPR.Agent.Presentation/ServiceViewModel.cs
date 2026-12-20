using CommunityToolkit.Mvvm.ComponentModel;
using MTPR.Agent.Client;

namespace MTPR.Agent.Presentation;

/// <summary>
/// A part of the application that sends requests to the agent service. What the service refuses is shown where the user asked for it,
/// and a service that cannot be reached is reported to the shell, which shows that the connection is lost.
/// </summary>
/// <param name="unreachable">Receives the message of a request that did not reach the service.</param>
public abstract class ServiceViewModel(Action<string> unreachable) : ObservableObject
{
    private string? problem;

    /// <summary>
    /// Gets what the service refused at the last request, in its words; <see langword="null"/> when it refused nothing.
    /// </summary>
    public string? Problem
    {
        get => problem;
        protected set => SetProperty(ref problem, value);
    }

    /// <summary>
    /// Says that the service cannot be reached.
    /// </summary>
    /// <param name="message">What went wrong.</param>
    protected void ReportUnreachable(string message) => unreachable(message);

    /// <summary>
    /// Sends requests to the service, and shows what it refused.
    /// </summary>
    /// <param name="request">Sends the requests.</param>
    /// <returns><see langword="true"/> when the service refused nothing.</returns>
    protected async Task<bool> SendAsync(Func<Task> request)
    {
        ArgumentNullException.ThrowIfNull(request);

        Problem = null;

        try
        {
            await request();

            return true;
        }
        catch (AgentServiceException exception)
        {
            Problem = exception.Message;

            // An answer has a status. Without one the request did not arrive, or its answer did not come back.
            if (exception.Status is null)
            {
                unreachable(exception.Message);
            }

            return false;
        }
    }
}
