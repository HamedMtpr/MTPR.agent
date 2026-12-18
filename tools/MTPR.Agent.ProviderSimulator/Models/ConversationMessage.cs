using System.Text.Json.Serialization;

namespace MTPR.Agent.ProviderSimulator.Models;

/// <summary>
/// One message of a conversation, in the form that the request of every protocol is reduced to.
/// </summary>
/// <param name="Role">Who wrote the message: <see cref="System"/>, <see cref="User"/>, <see cref="Assistant"/> or <see cref="Tool"/>.</param>
/// <param name="Text">The text of the message. Its JSON form is the list of its lines.</param>
public sealed record ConversationMessage(
    string Role,
    [property: JsonConverter(typeof(TextLinesConverter))] string Text)
{
    /// <summary>
    /// The role of the instructions for the model.
    /// </summary>
    public const string System = "system";

    /// <summary>
    /// The role of what is sent to the model: the task and the results of the tools.
    /// </summary>
    public const string User = "user";

    /// <summary>
    /// The role of what the model answered.
    /// </summary>
    public const string Assistant = "assistant";

    /// <summary>
    /// The role of the result of a call of a tool in the native form of a protocol.
    /// </summary>
    public const string Tool = "tool";

    /// <summary>
    /// Gets the roles that a message can have.
    /// </summary>
    public static IReadOnlyList<string> Roles { get; } = [System, User, Assistant, Tool];
}
