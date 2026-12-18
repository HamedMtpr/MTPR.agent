using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Options;

namespace MTPR.Agent.Core.Abstractions.Agents;

/// <summary>
/// Builds the system instructions that teach the model how to act as an agent.
/// </summary>
public interface ISystemPromptBuilder
{
    /// <summary>
    /// Builds the instructions. In the text protocol they describe how a tool is called and list the tools; in the native form
    /// the tools go with every request instead.
    /// </summary>
    /// <param name="tools">Definitions of the tools the model may call.</param>
    /// <param name="form">How the model calls the tools. <see cref="ToolCallForm.Auto"/> starts in the native form.</param>
    /// <returns>The system instructions.</returns>
    string Build(IReadOnlyList<ToolDefinition> tools, ToolCallForm form);
}
