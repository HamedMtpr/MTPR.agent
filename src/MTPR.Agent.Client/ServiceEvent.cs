using System.Text.Json.Serialization;

namespace MTPR.Agent.Client;

/// <summary>
/// Something that happened in a session. The fields beyond the first four belong to the type of the event, and the others are left out.
/// </summary>
public sealed record ServiceEvent
{
    /// <summary>
    /// Gets the number of the event in its session, starting at 1.
    /// </summary>
    public required long Sequence { get; init; }

    /// <summary>
    /// Gets the type of the event; see <see cref="ServiceEventTypes"/>.
    /// </summary>
    public required string Type { get; init; }

    /// <summary>
    /// Gets when it happened.
    /// </summary>
    public required DateTimeOffset Time { get; init; }

    /// <summary>
    /// Gets the run that it belongs to.
    /// </summary>
    public required string Run { get; init; }

    /// <summary>
    /// Gets the task of a run that started.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public TaskInfo? Task { get; init; }

    /// <summary>
    /// Gets the client that started a run, or that answered a request for approval.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Client { get; init; }

    /// <summary>
    /// Gets what the agent reported, such as <c>toolCompleted</c>.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Kind { get; init; }

    /// <summary>
    /// Gets the iteration of the loop of the agent in which it reported it.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Iteration { get; init; }

    /// <summary>
    /// Gets what the agent reported, in its words.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Message { get; init; }

    /// <summary>
    /// Gets what the run counted up to this event. It is left out when the event comes from a part of the agent that nobody counts,
    /// such as the knowledge of the workspace; the counts did not change then.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public CountsInfo? Counts { get; init; }

    /// <summary>
    /// Gets the call of a tool that the agent reported something about.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ToolCallInfo? Call { get; init; }

    /// <summary>
    /// Gets a request for approval.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ApprovalInfo? Approval { get; init; }

    /// <summary>
    /// Gets the identifier of the request for approval that was answered or that expired.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ApprovalId { get; init; }

    /// <summary>
    /// Gets whether the answer approved the action.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? Approved { get; init; }

    /// <summary>
    /// Gets how a run ended.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ResultInfo? Result { get; init; }
}
