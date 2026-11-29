using MTPR.Agent.Core.Abstractions.Agents;
using System.Globalization;
using System.Text;
using MTPR.Agent.Core.Models;

namespace MTPR.Agent.Core.Builders;

/// <summary>
/// Builds the system instructions of the agent, including the tool calling protocol.
/// </summary>
public sealed class SystemPromptBuilder : ISystemPromptBuilder
{
    private const string instructions =
        """
        You are a coding agent working inside a software repository.
        Complete the user's task step by step by calling the tools listed below.

        To call a tool, write a fenced block named tool_call that contains a JSON object
        with the tool "name" and its "arguments". You may write several blocks in one reply.

        ```tool_call
        {
          "name": "read_file",
          "arguments": { "path": "README.md" }
        }
        ```

        After your tool calls are executed, their results are sent back to you
        in tool_result elements. Use them to decide the next step.
        When the task is complete, reply with a final answer that summarizes what you did
        and do not include any tool_call block.
        """;

    /// <inheritdoc />
    public string Build(IReadOnlyList<ToolDefinition> tools)
    {
        ArgumentNullException.ThrowIfNull(tools);

        var builder = new StringBuilder(instructions)
            .AppendLine()
            .AppendLine()
            .AppendLine("Available tools:");

        foreach (var tool in tools)
        {
            builder
                .AppendLine()
                .AppendLine(CultureInfo.InvariantCulture, $"- {tool.Name}: {tool.Description}")
                .AppendLine(CultureInfo.InvariantCulture, $"  Arguments schema: {tool.ParametersSchema.GetRawText()}");
        }

        return builder.ToString().TrimEnd();
    }
}
