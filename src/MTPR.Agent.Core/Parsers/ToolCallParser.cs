using MTPR.Agent.Core.Abstractions.Agents;
using System.Text.Json;
using System.Text.RegularExpressions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Agents;

namespace MTPR.Agent.Core.Parsers;

/// <summary>
/// Reads tool calls written as <c>tool_call</c> fenced blocks containing a JSON object
/// with a <c>name</c> and optional <c>arguments</c>.
/// </summary>
public sealed partial class ToolCallParser : IToolCallParser
{
    /// <inheritdoc />
    public ToolCallParseResult Parse(string content, string idPrefix)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentException.ThrowIfNullOrWhiteSpace(idPrefix);

        var calls = new List<ToolCall>();
        var errors = new List<string>();

        foreach (Match match in blockPattern().Matches(content))
        {
            var id = $"{idPrefix}-{calls.Count + errors.Count + 1}";
            var (call, error) = parseBlock(id, match.Groups["json"].Value);

            if (call is not null)
            {
                calls.Add(call);
            }
            else
            {
                errors.Add(error!);
            }
        }

        var text = blockPattern().Replace(content, string.Empty).Trim();

        return new(text, calls, errors);
    }

    [GeneratedRegex(
        @"```tool_call[ \t]*\r?\n(?<json>.*?)```",
        RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex blockPattern();

    private static (ToolCall? Call, string? Error) parseBlock(string id, string json)
    {
        JsonElement root;

        try
        {
            root = JsonElement.Parse(json);
        }
        catch (JsonException exception)
        {
            return (null, $"Tool call is not valid JSON: {exception.Message}");
        }

        if (root.ValueKind != JsonValueKind.Object ||
            !root.TryGetProperty("name", out var name) ||
            name.ValueKind != JsonValueKind.String ||
            string.IsNullOrWhiteSpace(name.GetString()))
        {
            return (null, "Tool call must be a JSON object with a string 'name'.");
        }

        var arguments = root.TryGetProperty("arguments", out var value)
            ? value
            : JsonElement.Parse("{}");

        return (new ToolCall(id, name.GetString()!, arguments), null);
    }
}
