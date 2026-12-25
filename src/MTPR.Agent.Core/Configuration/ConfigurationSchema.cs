using System.Text.Json;

namespace MTPR.Agent.Core.Configuration;

/// <summary>
/// The form of the configuration of the agent: every setting with its type. A setting that is not listed is rejected.
/// </summary>
internal static class ConfigurationSchema
{
    public static JsonElement Root { get; } = JsonElement.Parse(
        """
        {
          "type": "object",
          "properties": {
            "model": { "type": "string" },
            "maxIterations": { "type": "integer" },
            "maxConsecutiveFailures": { "type": "integer" },
            "temperature": { "type": "number" },
            "maxOutputTokens": { "type": "integer" },
            "maxConversationCharacters": { "type": "integer" },
            "toolCalls": { "type": "string", "enum": ["native", "text", "auto"] },
            "verifyChange": { "type": "boolean" },
            "permissions": {
              "type": "object",
              "properties": {
                "mode": { "type": "string", "enum": ["default", "acceptEdits", "automatic", "readOnly", "autonomous"] },
                "rules": {
                  "type": "array",
                  "items": {
                    "type": "object",
                    "properties": {
                      "tool": { "type": "string" },
                      "access": { "type": "string", "enum": ["read", "write", "execute", "state", "extension"] },
                      "pattern": { "type": "string" },
                      "decision": { "type": "string", "enum": ["allow", "ask", "deny"] }
                    },
                    "required": ["decision"],
                    "additionalProperties": false
                  }
                }
              },
              "additionalProperties": false
            },
            "sandbox": {
              "type": "object",
              "properties": {
                "allowedExecutables": { "type": "array", "items": { "type": "string" } },
                "inheritedVariables": { "type": "array", "items": { "type": "string" } },
                "additionalInheritedVariables": { "type": "array", "items": { "type": "string" } },
                "variables": { "type": "object", "additionalProperties": { "type": "string" } },
                "commandTimeoutSeconds": { "type": "number" },
                "maxOutputCharacters": { "type": "integer" },
                "launcher": {
                  "type": "object",
                  "properties": {
                    "fileName": { "type": "string" },
                    "arguments": { "type": "array", "items": { "type": "string" } }
                  },
                  "required": ["fileName"],
                  "additionalProperties": false
                }
              },
              "additionalProperties": false
            },
            "limits": {
              "type": "object",
              "properties": {
                "maxDurationSeconds": { "type": "number" },
                "maxTotalTokens": { "type": "integer" },
                "maxCost": { "type": "number" },
                "maxModelCalls": { "type": "integer" },
                "maxToolCalls": { "type": "integer" },
                "maxToolOutputCharacters": { "type": "integer" }
              },
              "additionalProperties": false
            },
            "retry": {
              "type": "object",
              "properties": {
                "maxAttempts": { "type": "integer" },
                "initialDelaySeconds": { "type": "number" },
                "maxDelaySeconds": { "type": "number" }
              },
              "additionalProperties": false
            },
            "pricing": {
              "type": "object",
              "properties": {
                "currency": { "type": "string" },
                "models": {
                  "type": "object",
                  "additionalProperties": {
                    "type": "object",
                    "properties": {
                      "inputPerMillionTokens": { "type": "number" },
                      "outputPerMillionTokens": { "type": "number" }
                    },
                    "required": ["inputPerMillionTokens", "outputPerMillionTokens"],
                    "additionalProperties": false
                  }
                }
              },
              "additionalProperties": false
            },
            "audit": {
              "type": "object",
              "properties": {
                "directory": { "type": "string" },
                "keyVariable": { "type": "string" }
              },
              "additionalProperties": false
            },
            "secrets": {
              "type": "object",
              "properties": {
                "environmentVariables": { "type": "array", "items": { "type": "string" } }
              },
              "additionalProperties": false
            }
          },
          "additionalProperties": false
        }
        """);

    /// <summary>
    /// Finds the setting that the segments of an environment variable name, whatever their case.
    /// </summary>
    /// <param name="segments">The names of the sections on the way to the setting, and the name of the setting.</param>
    /// <param name="path">The names as the configuration writes them.</param>
    /// <param name="type">The type of the setting.</param>
    /// <returns><see langword="true"/> when the segments name a setting with a single value: a text, a number or a truth value.</returns>
    public static bool TryFindSetting(IReadOnlyList<string> segments, out List<string> path, out string type)
    {
        var schema = Root;

        path = [];
        type = string.Empty;

        foreach (var segment in segments)
        {
            var property = schema.TryGetProperty("properties", out var properties)
                ? properties.EnumerateObject().FirstOrDefault(candidate => candidate.Name.Equals(segment, StringComparison.OrdinalIgnoreCase))
                : default;

            if (property.Value.ValueKind == JsonValueKind.Undefined)
            {
                return false;
            }

            path.Add(property.Name);
            schema = property.Value;
        }

        type = schema.GetProperty("type").GetString()!;

        return type is "string" or "integer" or "number" or "boolean";
    }
}
