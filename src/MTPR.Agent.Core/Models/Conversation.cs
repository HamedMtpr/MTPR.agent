namespace MTPR.Agent.Core.Models;

/// <summary>
/// Keeps the ordered messages of a chat together with optional system instructions.
/// Every text is kept with line feeds as its line ends, whatever system wrote it, so that a model is sent the same conversation on every system.
/// </summary>
/// <param name="systemInstruction">Optional system instructions sent before every request.</param>
public sealed class Conversation(string? systemInstruction = null)
{
    private readonly List<ChatMessage> chatMessages = [];

    /// <summary>
    /// Gets the system instructions sent before every request.
    /// </summary>
    public string? SystemInstruction { get; } = systemInstruction is null ? null : withLineFeeds(systemInstruction);

    /// <summary>
    /// Gets the messages added so far, in order.
    /// </summary>
    public IReadOnlyList<ChatMessage> Messages => chatMessages;

    /// <summary>
    /// Appends a user message.
    /// </summary>
    /// <param name="content">Text of the message.</param>
    public void AddUserMessage(string content)
    {
        Add(ChatRole.User, content);
    }

    /// <summary>
    /// Appends an assistant message.
    /// </summary>
    /// <param name="content">Text of the message.</param>
    public void AddAssistantMessage(string content)
    {
        Add(ChatRole.Assistant, content);
    }

    /// <summary>
    /// Replaces the text of a message and keeps its role, for example to shorten a message that is no longer needed in full.
    /// </summary>
    /// <param name="index">The position of the message in <see cref="Messages"/>.</param>
    /// <param name="content">The new text of the message.</param>
    public void ReplaceMessage(int index, string content)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, chatMessages.Count);
        ArgumentException.ThrowIfNullOrWhiteSpace(content);

        chatMessages[index] = chatMessages[index] with { Content = withLineFeeds(content) };
    }

    /// <summary>
    /// Builds a request containing the system instructions and all messages so far.
    /// </summary>
    /// <param name="model">Identifier of the model to use.</param>
    /// <param name="temperature">Optional sampling temperature.</param>
    /// <param name="maxOutputTokens">Optional upper bound on generated tokens.</param>
    /// <returns>The request ready to be sent to a language model.</returns>
    public LanguageModelRequest CreateRequest(
        string model,
        double? temperature = null,
        int? maxOutputTokens = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(model);

        var messages = new List<ChatMessage>();

        if (!string.IsNullOrWhiteSpace(SystemInstruction))
        {
            messages.Add(new ChatMessage(ChatRole.System, SystemInstruction));
        }

        messages.AddRange(chatMessages);

        return new LanguageModelRequest(model, messages, temperature, maxOutputTokens);
    }

    private void Add(ChatRole role, string content)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(content);

        chatMessages.Add(new ChatMessage(role, withLineFeeds(content)));
    }

    // A model reads and writes line feeds. The agent builds its own texts with the line ends of the system that it runs on, and the output
    // of a command and a file of Windows bring their line ends along.
    private static string withLineFeeds(string text) => text.Replace("\r\n", "\n", StringComparison.Ordinal);
}
