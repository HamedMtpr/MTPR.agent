using System.Text.RegularExpressions;

namespace MTPR.Agent.Core.Parsers;

/// <summary>
/// A tool call that a reply holds in a form that the agent does not read: a block with another name, or the markup of another tool protocol.
/// A reply with such a call is no final answer, and its model has to be told that the call was not executed, also when it stands beside calls
/// that can be read. In the native form of the tool calls, the block of the text protocol is such a form as well.
/// </summary>
/// <param name="Found">What the reply holds, in words.</param>
/// <param name="Text">What the reply says before it.</param>
internal sealed partial record ToolCallAttempt(string Found, string Text)
{
    /// <summary>
    /// The form of a tool call in one sentence, for a model that left it.
    /// </summary>
    public const string Form =
        "To call a tool, write a fenced block named tool_call that contains a JSON object with the tool \"name\" and its \"arguments\".";

    /// <summary>
    /// The form of a tool call in one sentence, for a model that writes its calls as text while the tools come with the conversation.
    /// </summary>
    public const string NativeForm =
        "To call a tool, call it through the tool calling of the conversation, not in the text of the reply.";

    // A line of markup or of JSON begins with one of these, and the block around it with a fence.
    private const string markup = "<{[\"";
    private const string fence = "```";

    /// <summary>
    /// Looks for an attempt to call a tool in what a reply says beside its tool calls.
    /// </summary>
    /// <param name="reply">The reply of the model without the tool calls that can be read.</param>
    /// <param name="toolNames">The names of the tools that exist.</param>
    /// <returns>The attempt; <see langword="null"/> for a reply that tries to call no tool.</returns>
    public static ToolCallAttempt? Find(string reply, IEnumerable<string> toolNames)
    {
        // A block that is named almost like a tool call, or like the calls of another protocol, such as tool_code or function_call.
        // The block of a tool call itself is found here too when it cannot be read: when it is not closed, or when its content follows on the same line.
        if (blockPattern().Match(reply) is { Success: true } block)
        {
            return new($"a block named '{block.Groups["name"].Value}'", textBefore(reply, block.Index));
        }

        // The markup of another protocol names the tool as the value of an attribute or of a property: name="read_file" or "name": "read_file".
        HashSet<string> names = [.. toolNames];
        var named = attributePattern().Matches(reply).Concat(propertyPattern().Matches(reply))
            .Select(match => match.Groups["tool"])
            .FirstOrDefault(tool => names.Contains(tool.Value));

        return named is null
            ? null
            : new($"the tool '{named.Value}' in another form than a tool call", textBefore(reply, named.Index));
    }

    /// <summary>
    /// Says to the model that nothing of its reply was executed.
    /// </summary>
    /// <param name="native">Whether the tools come with the conversation in the native form of the provider.</param>
    public string DescribeAlone(bool native) =>
        $"The reply holds {Found}, which cannot be read as a tool call, so nothing was executed. {(native ? NativeForm : Form)} A final answer holds no call of a tool.";

    /// <summary>
    /// Says to the model that this call was not executed, while the calls beside it were.
    /// </summary>
    public string DescribeBesideCalls() =>
        $"The reply also holds {Found}, which cannot be read as a tool call, so that call was not executed. {Form}";

    // What a model says before its call is meant for the user, and the markup of the call is not. The call begins before the name of its tool,
    // with the first of the lines that belong to it.
    private static string textBefore(string reply, int position)
    {
        var before = reply[..position].Split('\n')[..^1];
        var end = before.Length;

        while (end > 0 && isMarkup(before[end - 1].TrimStart()))
        {
            end--;
        }

        return string.Join('\n', before[..end]).Trim();
    }

    private static bool isMarkup(string line) =>
        line.Length == 0 || line.StartsWith(fence, StringComparison.Ordinal) || markup.Contains(line[0], StringComparison.Ordinal);

    [GeneratedRegex(@"^[ \t]*```[ \t]*(?<name>[^\s`]*(?:tool|function)[^\s`]*)", RegexOptions.Multiline | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex blockPattern();

    [GeneratedRegex(@"\b(?:name|function|tool)\s*=\s*[""']?(?<tool>[\w.-]+)", RegexOptions.CultureInvariant)]
    private static partial Regex attributePattern();

    [GeneratedRegex(@"""(?:name|tool|tool_name|function|action)""\s*:\s*""(?<tool>[\w.-]+)""", RegexOptions.CultureInvariant)]
    private static partial Regex propertyPattern();
}
