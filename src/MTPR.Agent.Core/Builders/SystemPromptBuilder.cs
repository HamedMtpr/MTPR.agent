using System.Globalization;
using System.Text;
using MTPR.Agent.Core.Abstractions.Agents;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Options;

namespace MTPR.Agent.Core.Builders;

/// <summary>
/// Builds the system instructions of the agent: with the tool calling protocol of the agent and its tools in the text protocol,
/// and without them in the native form, in which the tools go with every request.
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

    private const string nativeInstructions =
        """
        You are a coding agent working inside a software repository.
        Complete the user's task step by step by calling the tools that come with this conversation.

        Call the tools through the tool calling of the conversation, never in the text of a reply.
        You may call several tools in one reply. The result of every call comes back to you,
        starting with its status. Use the results to decide the next step.
        When the task is complete, reply with a final answer that summarizes what you did
        and call no tool in it.
        """;

    /// <inheritdoc />
    public string Build(IReadOnlyList<ToolDefinition> tools, ToolCallForm form)
    {
        ArgumentNullException.ThrowIfNull(tools);

        if (form != ToolCallForm.Text)
        {
            return nativeInstructions;
        }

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
