using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Models;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.TestDoubles;

/// <summary>
/// A composite tool that runs its steps through the dispatcher of its call, one after the other, and succeeds when every step succeeded.
/// </summary>
public sealed class StubCompositeTool(string name, params string[] steps) : ICompositeTool
{
    public ToolDefinition Definition { get; } = new(name, $"Composite tool {name}", JsonTestData.Parse("{}"));

    public IReadOnlyList<string> StepNames => steps;

    public List<ToolCall> Calls { get; } = [];

    public async Task<ToolResult> ExecuteAsync(ToolCall call, CancellationToken cancellationToken)
    {
        Calls.Add(call);

        foreach (var (step, position) in steps.Select((step, index) => (step, index + 1)))
        {
            var result = await call.Steps!.DispatchAsync(new($"{call.Id}.{position}", step, JsonTestData.Parse("{}")), cancellationToken);

            if (result.Status != ToolStatus.Succeeded)
            {
                return new(call.Id, ToolStatus.Failed, $"{step} ended as {result.Status}.");
            }
        }

        return new(call.Id, ToolStatus.Succeeded, "Every step succeeded.");
    }
}
