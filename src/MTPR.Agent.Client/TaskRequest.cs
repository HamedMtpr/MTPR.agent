using System.Text.Json.Serialization;

namespace MTPR.Agent.Client;

/// <summary>
/// A task for a run.
/// </summary>
/// <param name="Kind"><c>message</c>, <c>coding</c>, <c>engineering</c> or <c>continuation</c>.</param>
/// <param name="Text">The task or the message as the user wrote it; empty for a continuation.</param>
/// <param name="EngineeringKind">The kind of an engineering task, such as <c>bugFix</c>; <c>general</c> when omitted.</param>
/// <param name="Target">The project or solution with which an engineering task is verified; the agent finds it when omitted.</param>
/// <param name="Identifier">The identifier of an engineering task, or of the task that a continuation continues.</param>
public sealed record TaskRequest(string Kind, string Text = "", string? EngineeringKind = null, string? Target = null, string? Identifier = null)
{
    /// <summary>
    /// Gets whether a message starts a new conversation, whose runs know nothing of the messages before it.
    /// The first message of a session starts one in any case.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool NewConversation { get; init; }

    /// <summary>
    /// Creates a message of the conversation of a session. It goes on with what the messages before it left.
    /// </summary>
    public static TaskRequest Message(string text, bool newConversation = false) => new("message", text) { NewConversation = newConversation };

    /// <summary>
    /// Creates a coding task, which knows nothing of the runs before it.
    /// </summary>
    public static TaskRequest Coding(string text) => new("coding", text);

    /// <summary>
    /// Creates an engineering task.
    /// </summary>
    public static TaskRequest Engineering(string text, string? kind = null, string? target = null, string? identifier = null) =>
        new("engineering", text, kind, target, identifier);

    /// <summary>
    /// Creates the continuation of an engineering task.
    /// </summary>
    public static TaskRequest Continuation(string identifier) => new("continuation", Identifier: identifier);
}
