using System.Text.Json;
using MTPR.Agent.Client;

namespace MTPR.Agent.Presentation.Tests.TestDoubles;

/// <summary>
/// Writes the events of a session as the service reports them, so that a test shows the application exactly what it is about.
/// </summary>
public static class Events
{
    /// <summary>
    /// The message of the runs whose test says no other one.
    /// </summary>
    public const string Question = "What does the sample do?";

    /// <summary>
    /// The name of the application in the service.
    /// </summary>
    public const string OwnName = "desktop";

    /// <summary>
    /// When everything happens, unless the test says that it happened later.
    /// </summary>
    public static readonly DateTimeOffset Moment = new(2026, 3, 4, 5, 6, 7, TimeSpan.Zero);

    /// <summary>
    /// Starts a run that answers a message of a conversation.
    /// </summary>
    public static ServiceEvent Started(string run, int conversation = 1, string text = Question, string client = OwnName) =>
        Started(run, new("message", text, "general", string.Empty, string.Empty) { Conversation = conversation, Message = 1 }, client);

    /// <summary>
    /// Starts a run with any task.
    /// </summary>
    public static ServiceEvent Started(string run, TaskInfo task, string client = OwnName) =>
        new() { Sequence = 1, Type = ServiceEventTypes.RunStarted, Time = Moment, Run = run, Client = client, Task = task };

    /// <summary>
    /// Lets the agent report something.
    /// </summary>
    public static ServiceEvent Reported(string kind, string message, int iteration = 1, CountsInfo? counts = null) =>
        new() { Sequence = 2, Type = ServiceEventTypes.Agent, Time = Moment, Run = "run-1", Kind = kind, Iteration = iteration, Message = message, Counts = counts };

    /// <summary>
    /// Lets a tool call start.
    /// </summary>
    public static ServiceEvent CallStarted(ToolCallInfo call) => about("toolStarted", call, 0);

    /// <summary>
    /// Lets a tool call end.
    /// </summary>
    /// <param name="call">The call with its result.</param>
    /// <param name="seconds">How long the tool worked.</param>
    public static ServiceEvent CallEnded(ToolCallInfo call, double seconds = 0) => about("toolCompleted", call, seconds);

    /// <summary>
    /// Lets the permissions deny a tool call.
    /// </summary>
    public static ServiceEvent CallDenied(ToolCallInfo call) => about("permissionDenied", call, 0);

    /// <summary>
    /// Describes a tool call that starts.
    /// </summary>
    /// <param name="tool">The tool.</param>
    /// <param name="arguments">What it is called with, as JSON.</param>
    /// <param name="id">The identifier of the call.</param>
    public static ToolCallInfo Call(string tool, string arguments = "{}", string id = "call-1-1") =>
        new(id, tool, JsonSerializer.Deserialize<JsonElement>(arguments));

    /// <summary>
    /// Asks the user for an approval.
    /// </summary>
    public static ServiceEvent Requested(string id, string action = "read_file", DateTimeOffset? expires = null) =>
        new()
        {
            Sequence = 3,
            Type = ServiceEventTypes.ApprovalRequested,
            Time = Moment,
            Run = "run-1",
            Approval = new(id, "run-1", action, "Read README.md", Moment, expires),
        };

    /// <summary>
    /// Answers a request for approval.
    /// </summary>
    public static ServiceEvent Answered(string id, bool approved, string client = OwnName) =>
        new() { Sequence = 4, Type = ServiceEventTypes.ApprovalAnswered, Time = Moment, Run = "run-1", ApprovalId = id, Approved = approved, Client = client };

    /// <summary>
    /// Ends a request for approval that nobody answered.
    /// </summary>
    public static ServiceEvent Expired(string id) =>
        new() { Sequence = 4, Type = ServiceEventTypes.ApprovalExpired, Time = Moment, Run = "run-1", ApprovalId = id };

    /// <summary>
    /// Ends a run.
    /// </summary>
    public static ServiceEvent Ended(string run, ResultInfo result) =>
        new() { Sequence = 5, Type = ServiceEventTypes.RunEnded, Time = Moment, Run = run, Result = result };

    /// <summary>
    /// Describes what a run used that cost something.
    /// </summary>
    public static UsageInfo UsageOf(decimal? cost, string currency = "USD") =>
        new(1, 1, 0, 0, ModelCalls: 1, ModelRetries: 0, PromptTokens: 10, CompletionTokens: 5, TokensEstimated: false, cost, currency, ToolCalls: 0, Commands: 0);

    private static ServiceEvent about(string kind, ToolCallInfo call, double seconds) =>
        new()
        {
            Sequence = 2,
            Type = ServiceEventTypes.Agent,
            Time = Moment.AddSeconds(seconds),
            Run = "run-1",
            Kind = kind,
            Iteration = 1,
            Message = $"{call.Tool} ({call.Id})",
            Call = call,
        };
}
