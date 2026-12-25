using System.Globalization;
using MTPR.Agent.Core.Builders;
using MTPR.Agent.Core.Models.Agents;

namespace MTPR.Agent.Core.Conversations;

/// <summary>
/// The texts with which a conversation goes on: the digest of its earlier messages, what the independent review of a message reads as its task,
/// and the notes that the agent program adds to a message.
/// </summary>
internal static class ConversationText
{
    private const int maxTextCharacters = 2_000;
    private const int maxReasonCharacters = 600;
    private const int maxDigestCharacters = 20_000;
    private const int maxRequirementsCharacters = 8_000;
    private const int maxListedFiles = 30;

    /// <summary>
    /// Describes the task of a message for the independent review. The reviewer knows nothing of the conversation, so a message that refers to
    /// an earlier one would say nothing to it. It also sees every change that is not committed, whichever message asked for it.
    /// </summary>
    public static string RequirementsOf(IReadOnlyList<ConversationTurn> turns, string request) =>
        $"""
        {request}

        The text above is the task. It is message {turns.Count + 1} of a conversation with the author, and the earlier messages below explain what it refers to.
        What they asked for was dealt with when they were sent. It can be committed already, so it is no defect when the changes lack it,
        and what of it is not committed yet is among the changes.

        {describe(turns, maxRequirementsCharacters)}
        """;

    /// <summary>
    /// Describes the earlier messages in front of a message, for a model that does not get them as they were.
    /// </summary>
    /// <param name="turns">The earlier messages.</param>
    /// <param name="message">The message to answer, with its notes.</param>
    /// <param name="maxCharacters">The limit of the conversation, of which the earlier messages take half at most.</param>
    public static string DigestOf(IReadOnlyList<ConversationTurn> turns, string message, int maxCharacters) =>
        $"""
        This conversation goes on. The agent program shortened its earlier messages to what follows. What was read and done to answer them is not part
        of this conversation any more, so read a file again before you rely on its content.

        {describe(turns, Math.Min(maxDigestCharacters, maxCharacters / 2))}

        The message to answer now:

        {message}
        """;

    /// <returns>The message with the notes of the agent program at its end, or the message itself when there are none.</returns>
    public static string WithNotes(string message, IReadOnlyList<string> notes) =>
        notes.Count == 0
            ? message
            : $"{message}\n\n[Notes of the agent program, not of the user:\n{string.Join('\n', notes.Select(note => $"- {note}"))}]";

    /// <summary>
    /// Says that the run of the last message ended without an answer, and which of its changes nobody verified.
    /// </summary>
    public static string NoteOnUnanswered(ConversationTurn turn)
    {
        var reason = ContextText.Shorten(ContextText.SingleLine(turn.Answer), maxReasonCharacters);
        var changes = turn.ChangedPaths.Count == 0
            ? "It changed no file."
            : $"It changed {list(turn.ChangedPaths)}, and these changes are not verified.";

        return $"The run of the message before ended without an answer: {turn.Status}. {reason} {changes}";
    }

    /// <summary>
    /// Says which files changed between two messages, and not through the agent.
    /// </summary>
    public static string NoteOnChanges(IReadOnlyList<string> paths) =>
        $"Since the run of the message before, and not through the agent, there changed {list(paths)}. Read what you need of them again before you rely on it.";

    // The newest messages explain most of what the next one refers to, so the oldest ones are left out. The last one is always part of the text.
    private static string describe(IReadOnlyList<ConversationTurn> turns, int maxCharacters)
    {
        List<string> elements = [];
        var remaining = maxCharacters;

        for (var index = turns.Count - 1; index >= 0; index--)
        {
            var element = describe(turns[index], index + 1);

            remaining -= element.Length;

            if (remaining < 0 && elements.Count > 0)
            {
                elements.Insert(0, string.Create(CultureInfo.InvariantCulture, $"(The first {index + 1} message(s) of the conversation are left out.)"));
                break;
            }

            elements.Insert(0, element);
        }

        return string.Join("\n\n", elements);
    }

    private static string describe(ConversationTurn turn, int number)
    {
        var changes = turn.ChangedPaths.Count == 0 ? string.Empty : $"\nChanged: {list(turn.ChangedPaths)}";

        return $"""
            <earlier_message number="{number}">
            {ContextText.Shorten(turn.Request, maxTextCharacters)}
            </earlier_message>
            <earlier_answer number="{number}" status="{turn.Status}">
            {ContextText.Shorten(turn.Answer, maxTextCharacters)}{changes}
            </earlier_answer>
            """;
    }

    private static string list(IReadOnlyList<string> paths)
    {
        var listed = string.Join(", ", paths.Take(maxListedFiles).Select(path => path.Length == 0 ? "one that is not known" : path));
        var more = paths.Count - maxListedFiles;

        return string.Create(CultureInfo.InvariantCulture, $"{paths.Count} file(s): {listed}{(more > 0 ? $" and {more} more" : string.Empty)}");
    }
}
