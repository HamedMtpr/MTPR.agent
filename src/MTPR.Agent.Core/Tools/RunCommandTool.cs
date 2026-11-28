using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models;

namespace MTPR.Agent.Core.Tools;

/// <summary>
/// Runs an allow-listed command in the workspace after the user approves.
/// </summary>
public sealed class RunCommandTool(
    ICommandPolicy commandPolicy,
    ICommandRunner commandRunner,
    IApprovalService approvalService,
    string workspaceRoot) : ITool
{
    /// <inheritdoc />
    public ToolDefinition Definition { get; } = new(
        "run_command",
        "Runs an allow-listed command in the workspace. Requires user approval.",
        ToolJson.Schema(
            """
            {
              "type": "object",
              "properties": {
                "command": { "type": "string" }
              },
              "required": ["command"],
              "additionalProperties": false
            }
            """));

    /// <inheritdoc />
    public async Task<ToolResult> ExecuteAsync(ToolCall call, CancellationToken cancellationToken)
    {
        var commandLine = ToolJson.GetString(call.Arguments, "command");

        if (!commandPolicy.IsAllowed(commandLine))
        {
            throw new PolicyViolationException($"The command '{commandLine}' is not allowed.");
        }

        var approved = await approvalService.RequestApprovalAsync(
            Definition.Name,
            $"Run '{commandLine}'.",
            cancellationToken);

        if (!approved)
        {
            return new(call.Id, ToolStatus.Denied, $"The user denied running '{commandLine}'.");
        }

        var parts = commandLine.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var result = await commandRunner.RunAsync(parts[0], parts[1..], workspaceRoot, cancellationToken);

        return ToolJson.FromCommand(call.Id, result);
    }
}
