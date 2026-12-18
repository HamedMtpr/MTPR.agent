using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace MTPR.Agent.ProviderSimulator.Protocols;

/// <summary>
/// The calls of tools in the native forms of the protocols, as the simulator reads them from a request and writes them into an answer.
/// A request reduces a call to a fenced block named <c>tool_call</c> in the text of its message, and a result to a <c>tool_result</c>
/// element, as the text protocol of the agent writes them, so that a responder reads a conversation in either form alike, and a recording
/// keeps it in one form. An answer, of a responder or of a recording, is text in that form; for a request that offers tools, its blocks
/// become the calls of the protocol, and what is left is the text of the answer.
/// </summary>
internal static partial class NativeCalls
{
    private static readonly JsonSerializerOptions wire = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <returns>A call as a block of the text protocol, with the identifier that the provider gave it.</returns>
    public static string Block(string? id, string name, string arguments)
    {
        JsonObject call = new();

        if (!string.IsNullOrEmpty(id))
        {
            call["id"] = id;
        }

        call["name"] = name;
        call["arguments"] = (JsonNode?)objectOf(arguments) ?? JsonValue.Create(arguments);

        return $"```tool_call\n{call.ToJsonString(wire)}\n```";
    }

    /// <returns>The text of a message of the model, followed by its calls as blocks.</returns>
    public static string WithBlocks(string text, IReadOnlyList<string> blocks) =>
        string.Join("\n\n", new[] { text }.Concat(blocks).Where(part => part.Length > 0));

    /// <returns>The result of a call as an element of the text protocol, with the identifier of its call and the name of its tool when they are known.</returns>
    public static string Result(string? id, string? name, string content)
    {
        var attributes = (string.IsNullOrEmpty(id) ? string.Empty : $" id=\"{id}\"") + (string.IsNullOrEmpty(name) ? string.Empty : $" name=\"{name}\"");

        return $"<tool_result{attributes}>\n{content}\n</tool_result>";
    }

    /// <summary>
    /// Takes the calls out of an answer: every block that names a tool becomes a call, with an identifier that is the same in every run
    /// that sends the same requests. A block that cannot be read stays in the text, as the model wrote it.
    /// </summary>
    /// <param name="answer">The answer in the text form.</param>
    /// <param name="sequence">The position of the exchange in its run, which the identifiers of its calls are made of.</param>
    /// <returns>The text without the calls, and the calls.</returns>
    public static (string Text, IReadOnlyList<CompletionCall> Calls) Split(string answer, int sequence)
    {
        List<CompletionCall> calls = [];
        var text = blockPattern().Replace(answer, match =>
        {
            if (callOf(match.Groups["json"].Value) is not { } call)
            {
                return match.Value;
            }

            calls.Add(new($"call_{sequence}_{calls.Count + 1}", call.Name, call.Arguments));

            return string.Empty;
        });

        return (calls.Count == 0 ? answer : text.Trim(), calls);
    }

    private static (string Name, string Arguments)? callOf(string json)
    {
        try
        {
            var root = JsonElement.Parse(json);

            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("name", out var name)
                || name.ValueKind != JsonValueKind.String
                || string.IsNullOrWhiteSpace(name.GetString()))
            {
                return null;
            }

            var arguments = root.TryGetProperty("arguments", out var value) && value.ValueKind == JsonValueKind.Object ? value.GetRawText() : "{}";

            return (name.GetString()!, arguments);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static JsonObject? objectOf(string arguments)
    {
        try
        {
            return JsonNode.Parse(arguments) as JsonObject;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    // The block of the text protocol, as the parser of the agent reads it.
    [GeneratedRegex(@"```tool_call[ \t]*\r?\n(?<json>.*?)```", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex blockPattern();
}
