using System.Text.Json;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Generators;
using MTPR.Agent.Core.Models;

namespace MTPR.Agent.Core.Tools;

/// <summary>
/// Generates a conventional commit message suggestion based on the current changes.
/// </summary>
public sealed class GenerateCommitMessageTool(
    ICommandRunner commandRunner,
    string workspaceRoot) : ITool
{
    /// <inheritdoc />
    public ToolDefinition Definition { get; } = new(
        "generate_commit_message",
        "Generates a conventional commit message suggestion based on git diff output. The message follows the type(scope): summary format required by the commit guide.",
        ToolJson.Schema(
            """
            {
              "type": "object",
              "properties": {},
              "additionalProperties": false
            }
            """));

    /// <inheritdoc />
    public async Task<ToolResult> ExecuteAsync(ToolCall call, CancellationToken cancellationToken)
    {
        var generator = new CommitMessageGenerator(commandRunner, workspaceRoot);
        var message = await generator.GenerateAsync(cancellationToken);

        return new(call.Id, ToolStatus.Succeeded, message);
    }
}
