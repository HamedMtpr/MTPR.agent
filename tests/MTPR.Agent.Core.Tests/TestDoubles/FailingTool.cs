using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Models;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.TestDoubles;

public sealed class FailingTool : ITool
{
    public ToolDefinition Definition { get; } = new(
        "read_file",
        "Always fails",
        JsonTestData.Parse("{}"));

    public Task<ToolResult> ExecuteAsync(ToolCall call, CancellationToken cancellationToken) =>
        Task.FromResult(new ToolResult(call.Id, ToolStatus.Failed, "failed"));
}
