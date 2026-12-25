using System.Text.Json.Nodes;
using MTPR.Agent.Core.Builders;
using MTPR.Agent.Core.Models;

namespace MTPR.Agent.Core.Runners;

/// <summary>
/// Keeps the conversation of a long run within a limit by shortening its oldest long messages.
/// The instructions, the task, which is the first message, and the latest messages stay as they are, and so do the messages that the conversation keeps:
/// what the user wrote and what the agent answered in the earlier runs of the same conversation.
/// Nothing is summarized: what a shortened message said can be read again with a tool.
/// In the native form of the tool calls, the long arguments of an earlier call count as well, and they are replaced by a note
/// that is still a JSON object, because the provider reads them as one.
/// </summary>
internal static class ConversationCompactor
{
    private const int keptRecentMessages = 4;
    private const int keptCharacters = 300;
    private const int shortestCompactedMessage = 600;

    /// <param name="conversation">The conversation to shorten.</param>
    /// <param name="maxCharacters">The upper bound on the characters of the instructions and the messages together.</param>
    /// <returns>The number of messages that were shortened.</returns>
    public static int Compact(Conversation conversation, int maxCharacters)
    {
        var messages = conversation.Messages;
        var total = lengthOf(conversation.SystemInstruction) + messages.Sum(lengthOf);
        var shortened = 0;

        for (var index = 1; index < messages.Count - keptRecentMessages && total > maxCharacters; index++)
        {
            var saved = shorten(conversation, index);

            total -= saved;
            shortened += saved > 0 ? 1 : 0;
        }

        return shortened;
    }

    /// <summary>
    /// Shortens the steps of earlier runs, whatever the length of the conversation is. What the next message needs of them can be read again,
    /// and a conversation that keeps every step would send all of them with every call of the model.
    /// </summary>
    /// <param name="conversation">The conversation to shorten.</param>
    /// <param name="end">The position of the first message that stays as it is.</param>
    /// <returns>The number of messages that were shortened.</returns>
    public static int Condense(Conversation conversation, int end)
    {
        var shortened = 0;

        for (var index = 0; index < end; index++)
        {
            shortened += shorten(conversation, index) > 0 ? 1 : 0;
        }

        return shortened;
    }

    /// <returns>The number of characters of the instructions and of the messages that are never shortened.</returns>
    public static int KeptLengthOf(Conversation conversation) =>
        lengthOf(conversation.SystemInstruction) + conversation.Messages.Where((_, index) => conversation.IsKept(index)).Sum(lengthOf);

    /// <returns>The number of characters that shortening the message saved.</returns>
    private static int shorten(Conversation conversation, int index)
    {
        if (conversation.IsKept(index))
        {
            return 0;
        }

        var message = conversation.Messages[index];

        // A shortened message is shorter than this, so it is never shortened again.
        if (message.Content.Length >= shortestCompactedMessage)
        {
            conversation.ReplaceMessage(index, shorten(message.Content));
        }

        if (message.ToolCalls.Any(isLong))
        {
            conversation.ReplaceToolCalls(index, [.. message.ToolCalls.Select(call => isLong(call) ? call with { Arguments = noteFor(call) } : call)]);
        }

        return lengthOf(message) - lengthOf(conversation.Messages[index]);
    }

    private static int lengthOf(string? instructions) => instructions?.Length ?? 0;

    private static int lengthOf(ChatMessage message) => message.Content.Length + message.ToolCalls.Sum(call => call.Arguments.Length);

    private static bool isLong(NativeToolCall call) => call.Arguments.Length >= shortestCompactedMessage;

    private static string shorten(string content)
    {
        var kept = ContextText.Cut(content, keptCharacters);

        // A conversation has line feeds on every system, so the length of what is put into it is the length that it keeps.
        return $"{kept}\n[{content.Length - kept.Length} more characters of this earlier message were removed"
            + " to keep the conversation within its limit. Use a tool again when what they said is needed.]";
    }

    private static string noteFor(NativeToolCall call) =>
        new JsonObject
        {
            ["removed"] = $"The {call.Arguments.Length} characters of the arguments of this earlier call were removed to keep the conversation within its limit.",
        }.ToJsonString();
}
