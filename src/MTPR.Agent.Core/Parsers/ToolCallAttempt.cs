using System.Text.RegularExpressions;

namespace MTPR.Agent.Core.Parsers;

/// <summary>
/// Recognizes a reply that tries to call a tool in a form that the agent does not read: a block with another name, or the markup
/// of another tool protocol. Such a reply is no final answer, and its model has to be told that nothing was executed.
/// In the native form of the tool calls, the block of the text protocol is such a form as well.
/// </summary>
internal static partial class ToolCallAttempt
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

    /// <summary>
    /// Looks for an attempt to call a tool in a reply that holds no tool call.
    /// </summary>
    /// <param name="reply">The reply of the model.</param>
    /// <param name="toolNames">The names of the tools that exist.</param>
    /// <param name="native">Whether the tools come with the conversation in the native form of the provider.</param>
    /// <returns>What to tell the model; <see langword="null"/> for a reply that tries to call no tool.</returns>
    public static string? Describe(string reply, IEnumerable<string> toolNames, bool native = false)
    {
        var form = native ? NativeForm : Form;

        // A block that is named almost like a tool call, or like the calls of another protocol, such as tool_code or function_call.
        // The block of a tool call itself is found here too when it cannot be read: when it is not closed, or when its content follows on the same line.
        if (blockPattern().Match(reply) is { Success: true } block)
        {
            return describe($"a block named '{block.Groups["name"].Value}'", form);
        }

        // The markup of another protocol names the tool as the value of an attribute or of a property: name="read_file" or "name": "read_file".
        HashSet<string> names = [.. toolNames];
        var named = attributePattern().Matches(reply).Concat(propertyPattern().Matches(reply))
            .Select(match => match.Groups["tool"].Value)
            .FirstOrDefault(names.Contains);

        return named is null ? null : describe($"the tool '{named}' in another form than a tool call", form);
    }

    private static string describe(string found, string form) =>
        $"The reply holds {found}, which cannot be read as a tool call, so nothing was executed. {form} A final answer holds no call of a tool.";

    [GeneratedRegex(@"^[ \t]*```[ \t]*(?<name>[^\s`]*(?:tool|function)[^\s`]*)", RegexOptions.Multiline | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex blockPattern();

    [GeneratedRegex(@"\b(?:name|function|tool)\s*=\s*[""']?(?<tool>[\w.-]+)", RegexOptions.CultureInvariant)]
    private static partial Regex attributePattern();

    [GeneratedRegex(@"""(?:name|tool|tool_name|function|action)""\s*:\s*""(?<tool>[\w.-]+)""", RegexOptions.CultureInvariant)]
    private static partial Regex propertyPattern();
}
