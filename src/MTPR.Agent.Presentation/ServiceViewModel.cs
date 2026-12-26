using CommunityToolkit.Mvvm.ComponentModel;
using MTPR.Agent.Client;

namespace MTPR.Agent.Presentation;

/// <summary>
/// A part of the application that sends requests to the agent service. What the service refuses is shown where the user asked for it,
/// and a service that cannot be reached is reported to the shell, which shows that the connection is lost.
/// </summary>
public abstract class ServiceViewModel : ObservableObject
{
    private readonly Action<string> unreachable;
    private string? problem;

    /// <summary>
    /// Initializes the part.
    /// </summary>
    /// <param name="requests">The order of the requests that depend on each other, which all parts share that work with the same connection.</param>
    /// <param name="unreachable">Receives the message of a request that did not reach the service.</param>
    protected ServiceViewModel(RequestSequence requests, Action<string> unreachable)
    {
        ArgumentNullException.ThrowIfNull(requests);

        Requests = requests;
        this.unreachable = unreachable;
    }

    /// <summary>
    /// Gets what the service refused at the last request, in its words; <see langword="null"/> when it refused nothing.
    /// </summary>
    public string? Problem
    {
        get => problem;
        protected set => SetProperty(ref problem, value);
    }

    /// <summary>
    /// Gets the order of the requests that depend on each other.
    /// </summary>
    protected RequestSequence Requests { get; }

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

    /// <summary>
    /// Reads something from the service, after everything that the user asked for before, so that an answer that comes late does not show
    /// what was replaced meanwhile.
    /// </summary>
    /// <param name="request">Sends the requests.</param>
    /// <returns>A task that completes when the answers are shown, or when the service refused to give them.</returns>
    protected Task ReadAsync(Func<Task> request) => Requests.ReadAsync(() => SendAsync(request));

    /// <summary>
    /// Changes something in the service, after everything that the user asked for before. The next message waits for the change.
    /// </summary>
    /// <param name="request">Sends the requests.</param>
    /// <returns><see langword="true"/> when the service refused nothing.</returns>
    protected Task<bool> ChangeAsync(Func<Task> request) => Requests.ChangeAsync(async () => await SendAsync(request) ? null : Problem);
}
