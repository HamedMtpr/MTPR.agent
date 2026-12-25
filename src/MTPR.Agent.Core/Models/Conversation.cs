namespace MTPR.Agent.Core.Models;

/// <summary>
/// Keeps the ordered messages of a chat together with optional system instructions.
/// Every text is kept with line feeds as its line ends, whatever system wrote it, so that a model is sent the same conversation on every system.
/// </summary>
/// <param name="systemInstruction">Optional system instructions sent before every request.</param>
public sealed class Conversation(string? systemInstruction = null)
{
    private readonly List<ChatMessage> chatMessages = [];
    private readonly HashSet<int> keptMessages = [];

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
    /// Appends an assistant message in which the model called tools in the native form of its provider. The calls stay as the model
    /// wrote them, because the provider reads them back with their results.
    /// </summary>
    /// <param name="content">The text that the model wrote besides the calls; it can be empty.</param>
    /// <param name="calls">The calls, of which there is at least one.</param>
    public void AddAssistantMessage(string content, IReadOnlyList<NativeToolCall> calls)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(calls);
        ArgumentOutOfRangeException.ThrowIfZero(calls.Count);

        chatMessages.Add(new ChatMessage(ChatRole.Assistant, withLineFeeds(content)) { ToolCalls = [.. calls] });
    }

    /// <summary>
    /// Appends the result of a call of a tool in the native form, bound to the call that it answers.
    /// </summary>
    /// <param name="callId">The identifier that the provider gave the call; empty when it gave none.</param>
    /// <param name="toolName">The name of the tool that was called.</param>
    /// <param name="content">What the call returned.</param>
    /// <param name="isError">Whether the call did not succeed.</param>
    public void AddToolResult(string callId, string toolName, string content, bool isError)
    {
        ArgumentNullException.ThrowIfNull(callId);
        ArgumentNullException.ThrowIfNull(toolName);
        ArgumentException.ThrowIfNullOrWhiteSpace(content);

        chatMessages.Add(new ChatMessage(ChatRole.Tool, withLineFeeds(content)) { ToolCallId = callId, ToolName = toolName, IsError = isError });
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
    /// Replaces the calls of tools of an assistant message and keeps its text, for example to shorten arguments that are no longer needed in full.
    /// </summary>
    /// <param name="index">The position of the message in <see cref="Messages"/>.</param>
    /// <param name="calls">The calls that replace those of the message, one for each of them.</param>
    public void ReplaceToolCalls(int index, IReadOnlyList<NativeToolCall> calls)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, chatMessages.Count);
        ArgumentNullException.ThrowIfNull(calls);

        if (calls.Count != chatMessages[index].ToolCalls.Count)
        {
            throw new ArgumentException("Every call of the message needs one call that replaces it.", nameof(calls));
        }

        chatMessages[index] = chatMessages[index] with { ToolCalls = [.. calls] };
    }

    /// <summary>
    /// Keeps a message in full: a conversation that becomes too long is shortened in its other messages.
    /// </summary>
    /// <param name="index">The position of the message in <see cref="Messages"/>.</param>
    public void Keep(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, chatMessages.Count);

        keptMessages.Add(index);
    }

    /// <summary>
    /// Determines whether a message stays in full when the conversation is shortened.
    /// </summary>
    /// <param name="index">The position of the message in <see cref="Messages"/>.</param>
    /// <returns><see langword="true"/> when <see cref="Keep"/> was called for the message.</returns>
    public bool IsKept(int index) => keptMessages.Contains(index);

    /// <summary>
    /// Creates a conversation with other system instructions that has the same messages, and that keeps the same of them in full.
    /// </summary>
    /// <param name="instructions">The system instructions of the new conversation.</param>
    /// <returns>The new conversation. This one stays as it is.</returns>
    public Conversation WithInstructions(string? instructions)
    {
        var copy = new Conversation(instructions);

        copy.chatMessages.AddRange(chatMessages);
        copy.keptMessages.UnionWith(keptMessages);

        return copy;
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
