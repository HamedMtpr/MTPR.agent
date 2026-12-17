using System.IO.Pipelines;
using System.Net;
using System.Text;
using System.Text.Json;
using MTPR.Agent.Client;

namespace MTPR.Agent.Cli.Tests.TestDoubles;

/// <summary>
/// Stands in for the agent service: the test decides which events come and when, and how the service answers the requests for approval.
/// The events come on one connection; a connection after it learns that the session is gone.
/// </summary>
public sealed class ScriptedService : HttpMessageHandler
{
    private static readonly DateTimeOffset time = new(2026, 12, 16, 12, 0, 0, TimeSpan.Zero);

    private readonly Pipe events = new();
    private readonly Lock gate = new();
    private long sequence;
    private int connections;

    public static ServiceHandshake Handshake { get; } = new(ServiceProtocol.Version, new("http://127.0.0.1:5000/"), "the-secret");

    /// <summary>
    /// Gets or sets how the service answers a request for approval.
    /// </summary>
    public HttpStatusCode AnswerStatus { get; set; } = HttpStatusCode.OK;

    /// <summary>
    /// Gets the requests that changed something, such as <c>POST v1/sessions/session-1/runs/run-1/approvals/a {"approved":true}</c>.
    /// </summary>
    public List<string> Commands { get; } = [];

    public TaskCompletionSource CommandArrived { get; private set; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public static ApprovalInfo Approval(string id) => new(id, "run-1", "read_file", "Read 'README.md'.", time, time.AddMinutes(10));

    public Task StartedAsync() =>
        sendAsync(new() { Sequence = 0, Type = ServiceEventTypes.RunStarted, Time = time, Run = "run-1", Task = new("coding", "Read the README.", "general", "", ""), Client = "console" });

    public Task RequestedAsync(string approval) =>
        sendAsync(new() { Sequence = 0, Type = ServiceEventTypes.ApprovalRequested, Time = time, Run = "run-1", Approval = Approval(approval) });

    public Task AnsweredAsync(string approval, bool approved, string client) =>
        sendAsync(new() { Sequence = 0, Type = ServiceEventTypes.ApprovalAnswered, Time = time, Run = "run-1", ApprovalId = approval, Approved = approved, Client = client });

    public Task OtherRunAsync() =>
        sendAsync(new() { Sequence = 0, Type = ServiceEventTypes.Agent, Time = time, Run = "run-0", Kind = "runStarted", Iteration = 0, Message = "Another run." });

    public Task EndedAsync(string status = "succeeded") =>
        sendAsync(new() { Sequence = 0, Type = ServiceEventTypes.RunEnded, Time = time, Run = "run-1", Result = new(status, "Done.", 2, null) });

    /// <summary>
    /// Ends the connection of the events without the end of the run.
    /// </summary>
    public Task BreakAsync() => events.Writer.CompleteAsync().AsTask();

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var path = request.RequestUri!.AbsolutePath.TrimStart('/');

        if (request.Method == HttpMethod.Get && path.EndsWith("/events", StringComparison.Ordinal))
        {
            return Interlocked.Increment(ref connections) == 1
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(events.Reader.AsStream()) }
                : json(HttpStatusCode.NotFound, """{"error":"The agent service has no open session 'session-1'."}""");
        }

        var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);

        lock (gate)
        {
            Commands.Add($"{request.Method} {path} {body}".TrimEnd());
            CommandArrived.TrySetResult();
            CommandArrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        if (path.EndsWith("/stop", StringComparison.Ordinal))
        {
            return json(
                HttpStatusCode.Accepted,
                $$"""{"id":"run-1","session":"session-1","task":{"kind":"coding","text":"Read the README.","engineeringKind":"general","target":"","identifier":""},"client":"console","startedAt":"{{time:O}}","state":"running","result":null,"pendingApprovals":[]}""");
        }

        return AnswerStatus == HttpStatusCode.OK
            ? json(HttpStatusCode.OK, """{"outcome":"accepted"}""")
            : json(AnswerStatus, """{"error":"The request for approval does not wait for an answer any more."}""");
    }

    private async Task sendAsync(ServiceEvent happened)
    {
        var numbered = happened with { Sequence = Interlocked.Increment(ref sequence) };
        var frame = $"id: {numbered.Sequence}\nevent: {numbered.Type}\ndata: {JsonSerializer.Serialize(numbered, ServiceProtocol.Json)}\n\n";

        await events.Writer.WriteAsync(Encoding.UTF8.GetBytes(frame));
    }

    private static HttpResponseMessage json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
}
