using System.Security.Cryptography;
using System.Text;
using MTPR.Agent.ProviderSimulator.Models;

namespace MTPR.Agent.ProviderSimulator.Store;

/// <summary>
/// Hashes a conversation message by message, so that the hash of a conversation is found from the hash of the conversation that it continues.
/// The store finds with it which earlier request a request extends, and a replay finds with it whether a request is the recorded one.
/// </summary>
/// <remarks>
/// Two texts that differ only in how their lines end are the same text here. The agent builds its messages with the line ends of the system
/// that it runs on, so a run that was recorded on one system would otherwise never be the recorded one on another.
/// </remarks>
internal static class ConversationHash
{
    /// <returns>The hash of the conversation that has one message more than the conversation with the given hash.</returns>
    public static string Extend(string hash, ConversationMessage message) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"{hash}\n{message.Role}\n{normalize(message.Text)}")));

    /// <returns>The hash of every beginning of the conversation: of its first message, of its first two messages, and so on.</returns>
    public static IReadOnlyList<string> Prefixes(IEnumerable<ConversationMessage> messages)
    {
        List<string> hashes = [];
        var hash = string.Empty;

        foreach (var message in messages)
        {
            hash = Extend(hash, message);
            hashes.Add(hash);
        }

        return hashes;
    }

    /// <returns>Whether two messages have the same role and the same text, whatever the ends of their lines are.</returns>
    public static bool Same(ConversationMessage first, ConversationMessage second) =>
        first.Role == second.Role && normalize(first.Text) == normalize(second.Text);

    private static string normalize(string text) => text.Replace("\r\n", "\n", StringComparison.Ordinal);
}
