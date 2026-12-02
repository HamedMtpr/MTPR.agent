using System.Text.Json;
using MTPR.Agent.Core.Models;

namespace MTPR.Agent.Core.Tools;

/// <summary>
/// Helpers shared by tools to define schemas and read validated arguments.
/// </summary>
internal static class ToolJson
{
    public static JsonElement Schema(string json) => JsonElement.Parse(json);

    public static string GetString(JsonElement arguments, string name) =>
        arguments.GetProperty(name).GetString()!;

    public static string GetOptionalString(JsonElement arguments, string name, string fallback) =>
        arguments.TryGetProperty(name, out var value) ? value.GetString()! : fallback;

    public static IReadOnlyList<string> GetStrings(JsonElement arguments, string name) =>
        arguments.TryGetProperty(name, out var value)
            ? [.. value.EnumerateArray().Select(item => item.GetString()!)]
            : [];

    public static bool GetFlag(JsonElement arguments, string name) =>
        arguments.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;

    public static ToolResult FromCommand(string callId, CommandResult result) =>
        new(
            callId,
            result.ExitCode == 0 ? ToolStatus.Succeeded : ToolStatus.Failed,
            $"Exit code: {result.ExitCode}{Environment.NewLine}{result.Output}");
}
