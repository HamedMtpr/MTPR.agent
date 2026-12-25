using System.Text.Json;

namespace MTPR.Agent.Presentation.Chat;

/// <summary>
/// Finds what a tool call is about in its arguments, such as the file that it reads or the command that it runs. The names of the arguments
/// decide and not the name of the tool, so the tools of an extension are described as well.
/// </summary>
internal static class ToolCallSubject
{
    // The arguments that name what a call is about, the most telling one first.
    private static readonly string[] names = ["command", "query", "name", "path", "target", "project", "title", "notes"];

    // What says more about it, and belongs behind the argument that it says more about.
    private static readonly Dictionary<string, string> additions = new(StringComparer.Ordinal) { ["target"] = "filter", ["name"] = "version" };

    private static readonly string[] operationDetails = ["revision", "paths", "branch", "message"];

    /// <summary>
    /// Describes what a call is about in one line.
    /// </summary>
    /// <param name="arguments">What the tool was called with. A model can call it with anything.</param>
    /// <returns>The line; empty when the arguments do not say it.</returns>
    public static string Of(JsonElement arguments)
    {
        // Arguments that nobody could read are shown as the text that the model wrote.
        if (arguments.ValueKind != JsonValueKind.Object)
        {
            return Wording.FirstLine(arguments.ToString());
        }

        var texts = arguments.EnumerateObject()
            .Select(argument => (argument.Name, Text: textOf(argument.Value)))
            .Where(argument => argument.Text.Length > 0)
            .DistinctBy(argument => argument.Name)
            .ToDictionary(argument => argument.Name, argument => argument.Text, StringComparer.Ordinal);

        if (texts.TryGetValue("source", out var source) && texts.TryGetValue("destination", out var destination))
        {
            return $"{source} \u2192 {destination}";
        }

        if (texts.TryGetValue("operation", out var operation))
        {
            return string.Join(' ', operationDetails.Where(texts.ContainsKey).Select(name => texts[name]).Prepend(operation));
        }

        if (names.FirstOrDefault(texts.ContainsKey) is not { } telling)
        {
            return texts.Values.FirstOrDefault() ?? string.Empty;
        }

        return additions.TryGetValue(telling, out var addition) && texts.TryGetValue(addition, out var more)
            ? $"{texts[telling]} {more}"
            : texts[telling];
    }

    private static string textOf(JsonElement value) =>
        value.ValueKind switch
        {
            JsonValueKind.String => Wording.FirstLine(value.GetString()!),
            JsonValueKind.Array when value.EnumerateArray().All(item => item.ValueKind == JsonValueKind.String) =>
                Wording.FirstLine(string.Join(", ", value.EnumerateArray().Select(item => item.GetString()))),
            _ => string.Empty,
        };
}
