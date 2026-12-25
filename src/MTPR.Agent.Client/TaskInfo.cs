using System.Text.Json.Serialization;

namespace MTPR.Agent.Client;

/// <summary>
/// The task of a run, as the agent took it.
/// </summary>
/// <param name="Kind"><c>message</c>, <c>coding</c>, <c>engineering</c> or <c>continuation</c>.</param>
/// <param name="Text">The task or the message as the user wrote it; empty for a continuation.</param>
/// <param name="EngineeringKind">The kind of an engineering task, and <c>general</c> for the other tasks.</param>
/// <param name="Target">The project or solution with which an engineering task is verified; empty when the agent finds it.</param>
/// <param name="Identifier">The identifier of an engineering task, or of the task that a continuation continues; empty for a coding task and a message.</param>
public sealed record TaskInfo(string Kind, string Text, string EngineeringKind, string Target, string Identifier)
{
    /// <summary>
    /// Gets the number of the conversation that a message belongs to, from 1 in its session; <see langword="null"/> for a task that is no message.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Conversation { get; init; }

    /// <summary>
    /// Gets the number of a message in its conversation, from 1; <see langword="null"/> for a task that is no message.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Message { get; init; }
}
