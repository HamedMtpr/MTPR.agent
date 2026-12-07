using MTPR.Agent.Core.Abstractions.Extensions;
using MTPR.Agent.Core.Models;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.TestDoubles;

public sealed class WorkspaceChangingStubTool(string name, Action? change = null, string schema = "{}") : IWorkspaceChangingTool
{
    public ToolDefinition Definition { get; } = new(name, $"Changing tool {name}", JsonTestData.Parse(schema));

    public Task<ToolResult> ExecuteAsync(ToolCall call, CancellationToken cancellationToken)
    {
        change?.Invoke();

        return Task.FromResult(new ToolResult(call.Id, ToolStatus.Succeeded, Definition.Name));
    }
}
