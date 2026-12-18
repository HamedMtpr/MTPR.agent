using System.Text.Json;

namespace MTPR.Agent.ProviderSimulator.Protocols;

/// <summary>
/// A tool that a request offers in the native form of its protocol: what a responder needs to call it.
/// </summary>
/// <param name="Name">The name of the tool.</param>
/// <param name="Description">What the tool does.</param>
/// <param name="Schema">The JSON schema of the arguments.</param>
internal sealed record OfferedTool(string Name, string Description, string Schema)
{
    /// <summary>
    /// Reads the tools of a request body in any of the three forms: the functions of the chat completions protocol, the tools of the
    /// Messages protocol with their input schema, and the function declarations of the generate-content protocol.
    /// </summary>
    /// <param name="body">The body of the request, or its settings without the conversation.</param>
    /// <returns>The tools; none when the request offers none. A tool without a name has an empty one.</returns>
    public static IReadOnlyList<OfferedTool> From(JsonElement body)
    {
        if (body.ValueKind != JsonValueKind.Object || !body.TryGetProperty("tools", out var tools) || tools.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return [.. tools.EnumerateArray().Where(tool => tool.ValueKind == JsonValueKind.Object).SelectMany(toolsOf)];
    }

    private static IEnumerable<OfferedTool> toolsOf(JsonElement tool)
    {
        if (tool.TryGetProperty("function", out var function) && function.ValueKind == JsonValueKind.Object)
        {
            return [of(function, "parameters")];
        }

        if (tool.TryGetProperty("functionDeclarations", out var declarations) && declarations.ValueKind == JsonValueKind.Array)
        {
            return declarations.EnumerateArray()
                .Where(declaration => declaration.ValueKind == JsonValueKind.Object)
                .Select(declaration => of(declaration, declaration.TryGetProperty("parametersJsonSchema", out _) ? "parametersJsonSchema" : "parameters"));
        }

        return [of(tool, "input_schema")];
    }

    private static OfferedTool of(JsonElement tool, string schema) =>
        new(textOf(tool, "name"), textOf(tool, "description"), tool.TryGetProperty(schema, out var value) ? value.GetRawText() : "{}");

    private static string textOf(JsonElement tool, string name) =>
        tool.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : string.Empty;
}
