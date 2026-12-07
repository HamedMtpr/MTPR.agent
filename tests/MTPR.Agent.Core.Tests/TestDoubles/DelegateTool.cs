using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Models;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.TestDoubles;

public sealed class DelegateTool(string name, Func<ToolCall, CancellationToken, Task<ToolResult>> execute, string schema = "{}") : ITool
{
    public ToolDefinition Definition { get; } = new(name, $"Delegate tool {name}", JsonTestData.Parse(schema));

    public List<ToolCall> Calls { get; } = [];

    public Task<ToolResult> ExecuteAsync(ToolCall call, CancellationToken cancellationToken)
    {
        Calls.Add(call);

        return execute(call, cancellationToken);
    }
}
