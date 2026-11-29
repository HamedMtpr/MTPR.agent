using MTPR.Agent.Core.Models;

namespace MTPR.Agent.Core.Abstractions.Agents;

/// <summary>
/// Builds the system instructions that teach the model how to act as an agent.
/// </summary>
public interface ISystemPromptBuilder
{
    /// <summary>
    /// Builds the instructions, including the tool calling protocol and the available tools.
    /// </summary>
    /// <param name="tools">Definitions of the tools the model may call.</param>
    /// <returns>The system instructions.</returns>
    string Build(IReadOnlyList<ToolDefinition> tools);
}
