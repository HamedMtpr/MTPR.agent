using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Extensions;
using MTPR.Agent.Core.Models;

namespace MTPR.Agent.Core.Tools;

/// <summary>
/// Stands between the agent and a tool of an extension. It keeps the definition that was validated when the extension started,
/// stops waiting for a call that exceeds the time limit, and rejects calls after the extension was stopped.
/// </summary>
internal sealed class ExtensionTool(
    string extensionId,
    ITool tool,
    ToolDefinition definition,
    TimeSpan timeout,
    TimeProvider timeProvider) : ITool
{
    private ITool? inner = tool;

    /// <inheritdoc />
    public ToolDefinition Definition { get; } = definition;

    /// <inheritdoc />
    public async Task<ToolResult> ExecuteAsync(ToolCall call, CancellationToken cancellationToken)
    {
        var active = inner;

        if (active is null)
        {
            return failed(call, $"The extension '{extensionId}' is no longer active.");
        }

        try
        {
            var result = await ExtensionInvoker.InvokeAsync(
                token => active.ExecuteAsync(call, token),
                timeout,
                timeProvider,
                cancellationToken);

            return result is null
                ? failed(call, $"The tool '{Definition.Name}' of the extension '{extensionId}' returned no result.")
                : result with { CallId = call.Id };
        }
        catch (ExtensionTimeoutException exception)
        {
            return failed(call, $"The tool '{Definition.Name}' timed out: {exception.Message} Its work may still be running.");
        }
    }

    /// <summary>
    /// Drops the tool of the extension, so that the code of the extension can be unloaded while the agent still holds this object.
    /// </summary>
    public void Release() => inner = null;

    private static ToolResult failed(ToolCall call, string content) =>
        new(call.Id, ToolStatus.Failed, content);
}
