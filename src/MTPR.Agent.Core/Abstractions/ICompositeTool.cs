namespace MTPR.Agent.Core.Abstractions;

/// <summary>
/// A tool whose call runs other tools one after the other. The runner gives such a call the dispatcher of its steps
/// (<see cref="Models.ToolCall.Steps"/>), so that every step goes through the executor of every tool call. That the composite call is allowed
/// does not allow its steps. The composite call and its steps are recorded as parent and children: the limit of the tool calls and the time
/// of the tools count every step once, and the composite call itself not.
/// </summary>
public interface ICompositeTool : ITool
{
    /// <summary>
    /// Gets the names of the tools that a call runs, in their order. A call runs no other tool: the registry refuses a composite tool whose step
    /// is not a registered tool or is itself composite, and the dispatcher of a call refuses a call of anything else.
    /// </summary>
    IReadOnlyList<string> StepNames { get; }
}
