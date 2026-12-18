using System.Text.Json.Nodes;
using MTPR.Agent.Core.Builders;
using MTPR.Agent.Core.Models;

namespace MTPR.Agent.Core.Runners;

/// <summary>
/// Keeps the conversation of a long run within a limit by shortening its oldest long messages.
/// The instructions, the task, which is the first message, and the latest messages stay as they are.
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
        var total = (conversation.SystemInstruction?.Length ?? 0) + messages.Sum(lengthOf);
        var shortened = 0;

        for (var index = 1; index < messages.Count - keptRecentMessages && total > maxCharacters; index++)
        {
            var before = lengthOf(messages[index]);
            var content = messages[index].Content;

            // A shortened message is shorter than this, so it is never shortened again.
            if (content.Length >= shortestCompactedMessage)
            {
                conversation.ReplaceMessage(index, shorten(content));
            }

            if (messages[index].ToolCalls.Any(isLong))
            {
                conversation.ReplaceToolCalls(index, [.. messages[index].ToolCalls.Select(call => isLong(call) ? call with { Arguments = noteFor(call) } : call)]);
            }

            var after = lengthOf(messages[index]);

            if (after < before)
            {
                total -= before - after;
                shortened++;
            }
        }

        return shortened;
    }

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
