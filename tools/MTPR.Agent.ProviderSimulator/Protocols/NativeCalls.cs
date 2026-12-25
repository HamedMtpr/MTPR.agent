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
    private const string noArguments = "{}";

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

    /// <returns>The arguments of a call as the object that a protocol needs which has no place for anything else; an empty one when they are no object.</returns>
    public static JsonObject ObjectOf(string arguments) => objectOf(arguments) ?? [];

    /// <summary>
    /// Takes the calls out of an answer: every block that names a tool becomes a call. A block of a recorded service has the identifier that
    /// the service gave its call, which keeps the replay at the recorded requests. A block without one gets an identifier that is the same in
    /// every run that sends the same requests. A block that cannot be read stays in the text, as the model wrote it.
    /// </summary>
    /// <param name="answer">The answer in the text form.</param>
    /// <param name="sequence">The position of the exchange in its run, which the identifiers of calls without one are made of.</param>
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

            // The result of a call names it by its identifier, so no two calls of an answer have the same one.
            var identified = call.Id is not null && calls.TrueForAll(earlier => earlier.Id != call.Id);

            calls.Add(new(identified ? call.Id! : $"call_{sequence}_{calls.Count + 1}", call.Name, call.Arguments));

            return string.Empty;
        });

        return (calls.Count == 0 ? answer : text.Trim(), calls);
    }

    private static (string? Id, string Name, string Arguments)? callOf(string json)
    {
        try
        {
            var root = JsonElement.Parse(json);

            if (root.ValueKind != JsonValueKind.Object || textOf(root, "name") is not { } name)
            {
                return null;
            }

            return (textOf(root, "id"), name, argumentsOf(root));
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <returns>The text of a field; <see langword="null"/> when the object has no such field, or when it is blank or no text.</returns>
    private static string? textOf(JsonElement call, string field) =>
        call.TryGetProperty(field, out var value) && value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(value.GetString())
            ? value.GetString()
            : null;

    // A block keeps arguments that are no object as text, which is what the model wrote in their place. Anything else is read as no arguments.
    private static string argumentsOf(JsonElement call) =>
        call.TryGetProperty("arguments", out var value)
            ? value.ValueKind switch
            {
                JsonValueKind.Object => value.GetRawText(),
                JsonValueKind.String => value.GetString()!,
                _ => noArguments,
            }
            : noArguments;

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
