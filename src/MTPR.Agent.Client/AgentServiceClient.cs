using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace MTPR.Agent.Client;

/// <summary>
/// Sends the commands of the protocol to an agent service and follows the events of its sessions. Every request carries the secret
/// of the service and the name of the client, which the audit log records when the client starts a run or answers a request for approval.
/// </summary>
public sealed class AgentServiceClient : IDisposable
{
    private readonly HttpClient http;

    /// <summary>
    /// Initializes a client.
    /// </summary>
    /// <param name="handshake">The address and the secret of the service.</param>
    /// <param name="name">The name of the client, such as <c>console</c>.</param>
    /// <param name="handler">The handler of the requests; the one of .NET when omitted.</param>
    public AgentServiceClient(ServiceHandshake handshake, string name, HttpMessageHandler? handler = null)
    {
        ArgumentNullException.ThrowIfNull(handshake);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        // The events of a session come as long as the client reads them, so no time limit applies to a request.
        http = handler is null ? new() : new(handler);
        http.BaseAddress = handshake.Address;
        http.Timeout = Timeout.InfiniteTimeSpan;
        http.DefaultRequestHeaders.Authorization = new("Bearer", handshake.Secret);
        http.DefaultRequestHeaders.Add(ServiceProtocol.ClientHeader, name);
        Name = name;
    }

    /// <summary>
    /// Gets the name of the client.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets how often the client tries in a row to connect to the events of a session again, before it gives up.
    /// </summary>
    public int ReconnectAttempts { get; init; } = 5;

    /// <summary>
    /// Gets how long the client waits before it tries again.
    /// </summary>
    public TimeSpan ReconnectDelay { get; init; } = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Gets what the service says about itself.
    /// </summary>
    public Task<ServiceInfo> GetServiceAsync(CancellationToken cancellationToken) => sendAsync<ServiceInfo>(HttpMethod.Get, "v1/service", null, cancellationToken);

    /// <summary>
    /// Asks the service to stop. It closes its sessions, and their runs end as cancelled.
    /// </summary>
    public async Task StopServiceAsync(CancellationToken cancellationToken)
    {
        using var response = await sendAsync(HttpMethod.Post, "v1/service/stop", null, cancellationToken);
    }

    /// <summary>
    /// Gets the providers that the service can call.
    /// </summary>
    public Task<IReadOnlyList<ProviderInfo>> GetProvidersAsync(CancellationToken cancellationToken) =>
        sendAsync<IReadOnlyList<ProviderInfo>>(HttpMethod.Get, "v1/service/providers", null, cancellationToken);

    /// <summary>
    /// Chooses the provider that the runs call from now on, with its address and its key.
    /// </summary>
    /// <param name="request">The provider, its address, and its key or the environment variable of the service that holds it.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>What the service says about itself after the change.</returns>
    /// <exception cref="AgentServiceException">The service does not know the provider, or it cannot use the address, the key or the variable (400).</exception>
    public Task<ServiceInfo> ChangeProviderAsync(ProviderRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        return sendAsync<ServiceInfo>(HttpMethod.Put, "v1/service/provider", request, cancellationToken);
    }

    /// <summary>
    /// Changes the key of a provider. The provider that the runs call and its address stay what they are, also when another client changed them
    /// a moment before.
    /// </summary>
    /// <param name="provider">The name of the provider that the key belongs to. The runs need not call it.</param>
    /// <param name="request">The key, or the environment variable of the service that holds it.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>What the service says about itself after the change, and so about the provider that its runs call.</returns>
    /// <exception cref="AgentServiceException">The service does not know the provider (404), or it cannot use the key or the variable (400).</exception>
    public Task<ServiceInfo> ChangeKeyAsync(string provider, KeyRequest request, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(provider);
        ArgumentNullException.ThrowIfNull(request);

        return sendAsync<ServiceInfo>(HttpMethod.Put, $"v1/service/providers/{Uri.EscapeDataString(provider)}/key", request, cancellationToken);
    }

    /// <summary>
    /// Checks the connection to the provider: the service sends one short request to the model of its settings, with its key.
    /// A provider that charges for its answers charges for this one as well.
    /// </summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>What the check found.</returns>
    public Task<CheckInfo> CheckProviderAsync(CancellationToken cancellationToken) =>
        sendAsync<CheckInfo>(HttpMethod.Post, "v1/service/check", null, cancellationToken);

    /// <summary>
    /// Gets the settings of the runs.
    /// </summary>
    public Task<SettingsInfo> GetSettingsAsync(CancellationToken cancellationToken) => sendAsync<SettingsInfo>(HttpMethod.Get, "v1/settings", null, cancellationToken);

    /// <summary>
    /// Replaces the changes of the settings, for the runs that start from now on. Nothing is left of the changes before, whoever made them;
    /// <see cref="UpdateSettingsAsync"/> changes single settings among them.
    /// </summary>
    /// <param name="changes">The settings that replace single settings of the files of the service, in the form of a configuration file.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The settings.</returns>
    public Task<SettingsInfo> ChangeSettingsAsync(JsonObject changes, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(changes);

        return sendAsync<SettingsInfo>(HttpMethod.Put, "v1/settings", changes, cancellationToken);
    }

    /// <summary>
    /// Changes single settings, for the runs that start from now on. The changes before them stay where these name nothing, also when
    /// another client made them a moment before.
    /// </summary>
    /// <param name="changes">
    /// The settings to change, in the form of a configuration file; <c>null</c> in the place of a value takes a change back, so that the files
    /// of the service decide about the setting again.
    /// </param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The settings after the change.</returns>
    /// <exception cref="AgentServiceException">The settings cannot be used with the changes (400).</exception>
    public Task<SettingsInfo> UpdateSettingsAsync(JsonObject changes, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(changes);

        return sendAsync<SettingsInfo>(HttpMethod.Patch, "v1/settings", changes, cancellationToken);
    }

    /// <summary>
    /// Opens a session on a workspace.
    /// </summary>
    /// <exception cref="AgentServiceException">A session is open on the workspace or is being closed (409), or the workspace does not exist (400).</exception>
    public Task<SessionInfo> OpenSessionAsync(OpenSessionRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        return sendAsync<SessionInfo>(HttpMethod.Post, "v1/sessions", request, cancellationToken);
    }

    /// <summary>
    /// Gets the open session of a workspace, or opens one when the workspace has none. The service finds the workspace, so the client compares
    /// no paths: it neither knows whether two of them lead to one directory, nor whether a session opens between its question and its request.
    /// </summary>
    /// <param name="request">The workspace, and what a session is opened with. A session that is open keeps what it was opened with.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The session, and whether the request opened it.</returns>
    /// <exception cref="AgentServiceException">The session of the workspace is being closed (409), or the workspace does not exist (400).</exception>
    public async Task<(SessionInfo Session, bool Opened)> JoinSessionAsync(OpenSessionRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        using var response = await sendAsync(HttpMethod.Post, "v1/sessions", request with { Join = true }, cancellationToken);

        return (await readAsync<SessionInfo>(response, cancellationToken), response.StatusCode == HttpStatusCode.Created);
    }

    /// <summary>
    /// Finds the open session of a workspace.
    /// </summary>
    /// <param name="workspace">A full path of the workspace on the machine of the service. It need not be the one that the session was opened with.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The session, or <see langword="null"/> when none is open on the workspace.</returns>
    public async Task<SessionInfo?> FindSessionAsync(string workspace, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workspace);

        return (await sendAsync<WorkspaceInfo>(HttpMethod.Get, "v1/workspace?path=" + Uri.EscapeDataString(workspace), null, cancellationToken)).Session;
    }

    /// <summary>
    /// Gets the open sessions.
    /// </summary>
    public Task<IReadOnlyList<SessionInfo>> GetSessionsAsync(CancellationToken cancellationToken) =>
        sendAsync<IReadOnlyList<SessionInfo>>(HttpMethod.Get, "v1/sessions", null, cancellationToken);

    /// <summary>
    /// Gets a session.
    /// </summary>
    public Task<SessionInfo> GetSessionAsync(string session, CancellationToken cancellationToken) =>
        sendAsync<SessionInfo>(HttpMethod.Get, pathOf(session), null, cancellationToken);

    /// <summary>
    /// Gets the settings that the next run of a session works with.
    /// </summary>
    /// <param name="session">The session.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The settings: those that the session has of its own are the changes.</returns>
    public Task<SettingsInfo> GetSessionSettingsAsync(string session, CancellationToken cancellationToken) =>
        sendAsync<SettingsInfo>(HttpMethod.Get, pathOf(session) + "/settings", null, cancellationToken);

    /// <summary>
    /// Replaces the settings that a session has of its own: a permission mode and limits, for the runs that start in it from now on.
    /// Nothing is left of the ones before, whoever chose them; <see cref="UpdateSessionSettingsAsync"/> changes single settings among them.
    /// </summary>
    /// <param name="session">The session.</param>
    /// <param name="changes">
    /// The settings that replace those of the service, in the form of a configuration file with <c>permissions.mode</c> and <c>limits</c>;
    /// an empty object lets the session work with the settings of the service again.
    /// </param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The settings after the change.</returns>
    /// <exception cref="AgentServiceException">The settings cannot be used, or a session cannot have them of its own (400).</exception>
    public Task<SettingsInfo> ChangeSessionSettingsAsync(string session, JsonObject changes, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(changes);

        return sendAsync<SettingsInfo>(HttpMethod.Put, pathOf(session) + "/settings", changes, cancellationToken);
    }

    /// <summary>
    /// Changes single settings among those that a session has of its own, for the runs that start in it from now on. What the changes do not
    /// name stays as it is, also when another client changed it a moment before.
    /// </summary>
    /// <param name="session">The session.</param>
    /// <param name="changes">
    /// The settings to change, in the form of a configuration file with <c>permissions.mode</c> and <c>limits</c>; <c>null</c> in the place of
    /// a value removes the setting, so that the one of the service holds again.
    /// </param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The settings after the change.</returns>
    /// <exception cref="AgentServiceException">The settings cannot be used with the changes, or a session cannot have them of its own (400).</exception>
    public Task<SettingsInfo> UpdateSessionSettingsAsync(string session, JsonObject changes, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(changes);

        return sendAsync<SettingsInfo>(HttpMethod.Patch, pathOf(session) + "/settings", changes, cancellationToken);
    }

    /// <summary>
    /// Closes a session, whoever uses it. Its run, when one works, ends as cancelled. <see cref="ReleaseSessionAsync"/> closes a session only when
    /// nobody used it.
    /// </summary>
    public async Task CloseSessionAsync(string session, CancellationToken cancellationToken)
    {
        using var response = await sendAsync(HttpMethod.Delete, pathOf(session), null, cancellationToken);
    }

    /// <summary>
    /// Gives up a session that the client opened and does not need any more. The service closes it when nobody used it: no run was started in it,
    /// and it has no settings of its own. A session that somebody used stays open, and a run that works in it goes on. The service decides this
    /// as one step, so no run is lost that another client starts at the same time.
    /// </summary>
    /// <param name="session">The session.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>Whether the session is closed now.</returns>
    /// <exception cref="AgentServiceException">No open session has the identifier (404). A service of an earlier version does not know the request,
    /// answers it in the same way, and closes nothing.</exception>
    public async Task<bool> ReleaseSessionAsync(string session, CancellationToken cancellationToken) =>
        (await sendAsync<ReleaseInfo>(HttpMethod.Post, pathOf(session) + "/release", null, cancellationToken)).Closed;

    /// <summary>
    /// Starts a run in a session.
    /// </summary>
    public Task<RunInfo> StartRunAsync(string session, TaskRequest task, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(task);

        return sendAsync<RunInfo>(HttpMethod.Post, pathOf(session) + "/runs", task, cancellationToken);
    }

    /// <summary>
    /// Gets a run.
    /// </summary>
    public Task<RunInfo> GetRunAsync(string session, string run, CancellationToken cancellationToken) =>
        sendAsync<RunInfo>(HttpMethod.Get, pathOf(session, run), null, cancellationToken);

    /// <summary>
    /// Stops a run. It ends as cancelled at the next step of the agent.
    /// </summary>
    public Task<RunInfo> StopRunAsync(string session, string run, CancellationToken cancellationToken) =>
        sendAsync<RunInfo>(HttpMethod.Post, pathOf(session, run) + "/stop", null, cancellationToken);

    /// <summary>
    /// Answers a request for approval.
    /// </summary>
    /// <exception cref="AgentServiceException">The request does not wait any more (409), or it does not exist (404).</exception>
    public Task<AnswerInfo> AnswerAsync(string session, string run, string approval, bool approved, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(approval);

        return sendAsync<AnswerInfo>(
            HttpMethod.Post,
            $"{pathOf(session, run)}/approvals/{Uri.EscapeDataString(approval)}",
            new AnswerRequest(approved),
            cancellationToken);
    }

    /// <summary>
    /// Follows the events of a session: the events after a number, and then every event as it happens. A connection that breaks is
    /// made again, and the events go on after the last one that came. The events end when the session is closed.
    /// </summary>
    /// <param name="session">The session.</param>
    /// <param name="after">The number of the last event that the client has; 0 for all events.</param>
    /// <param name="cancellationToken">Ends the following.</param>
    /// <returns>The events, in their order.</returns>
    /// <exception cref="AgentServiceException">The service refused the events, or it cannot be reached after the attempts to connect again.</exception>
    public async IAsyncEnumerable<ServiceEvent> FollowAsync(string session, long after, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var path = pathOf(session) + "/events";
        var last = after;

        while (await connectAsync(path, last, cancellationToken) is { } response)
        {
            using (response)
            {
                await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
                await using var events = SseParser.Create(stream, (_, data) => JsonSerializer.Deserialize<ServiceEvent>(data, ServiceProtocol.Json)!)
                    .EnumerateAsync(cancellationToken)
                    .GetAsyncEnumerator(cancellationToken);

                while (await nextAsync(events))
                {
                    last = events.Current.Data.Sequence;

                    yield return events.Current.Data;
                }
            }
        }
    }

    /// <summary>
    /// Releases the connections of the client. A request that still waits for its answer ends with an <see cref="AgentServiceException"/>.
    /// </summary>
    public void Dispose() => http.Dispose();

    private static string pathOf(string session)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(session);

        return "v1/sessions/" + Uri.EscapeDataString(session);
    }

    private static string pathOf(string session, string run)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(run);

        return $"{pathOf(session)}/runs/{Uri.EscapeDataString(run)}";
    }

    // A connection that breaks while the events come ends the events of that connection; the next one goes on after the last event.
    private static async Task<bool> nextAsync(IAsyncEnumerator<SseItem<ServiceEvent>> events)
    {
        try
        {
            return await events.MoveNextAsync();
        }
        catch (IOException)
        {
            return false;
        }
    }

    /// <returns>The connection to the events, or <see langword="null"/> when the session is closed.</returns>
    private async Task<HttpResponseMessage?> connectAsync(string path, long last, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            using HttpRequestMessage request = new(HttpMethod.Get, path);

            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(ServiceProtocol.EventStream));
            request.Headers.Add("Last-Event-ID", last.ToString(CultureInfo.InvariantCulture));

            HttpResponseMessage response;

            try
            {
                response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            }
            catch (HttpRequestException) when (attempt <= ReconnectAttempts)
            {
                await Task.Delay(ReconnectDelay, cancellationToken);

                continue;
            }
            catch (HttpRequestException exception)
            {
                throw new AgentServiceException("The agent service cannot be reached.", exception);
            }

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                response.Dispose();

                return null;
            }

            await ensureSuccessAsync(response, cancellationToken);

            return response;
        }
    }

    private async Task<T> sendAsync<T>(HttpMethod method, string path, object? body, CancellationToken cancellationToken)
    {
        using var response = await sendAsync(method, path, body, cancellationToken);

        return await readAsync<T>(response, cancellationToken);
    }

    private async Task<HttpResponseMessage> sendAsync(HttpMethod method, string path, object? body, CancellationToken cancellationToken)
    {
        using HttpRequestMessage request = new(method, path);

        if (body is not null)
        {
            request.Content = JsonContent.Create(body, body.GetType(), options: ServiceProtocol.Json);
        }

        HttpResponseMessage response;

        try
        {
            response = await http.SendAsync(request, cancellationToken);
        }
        catch (HttpRequestException exception)
        {
            throw new AgentServiceException("The agent service cannot be reached.", exception);
        }
        catch (Exception exception) when (exception is ObjectDisposedException || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            // The caller cancelled nothing: a client that is closed ends its requests, whatever still waits for their answers.
            throw new AgentServiceException("The client of the agent service was closed before an answer came.", exception);
        }

        await ensureSuccessAsync(response, cancellationToken);

        return response;
    }

    private static async Task<T> readAsync<T>(HttpResponseMessage response, CancellationToken cancellationToken) =>
        (await response.Content.ReadFromJsonAsync<T>(ServiceProtocol.Json, cancellationToken))!;

    private static async Task ensureSuccessAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        using (response)
        {
            var text = await response.Content.ReadAsStringAsync(cancellationToken);

            throw new AgentServiceException(response.StatusCode, errorOf(text) ?? $"The agent service answered with the status {(int)response.StatusCode}.");
        }
    }

    private static string? errorOf(string text)
    {
        try
        {
            return JsonSerializer.Deserialize<ErrorInfo>(text, ServiceProtocol.Json)?.Error;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
