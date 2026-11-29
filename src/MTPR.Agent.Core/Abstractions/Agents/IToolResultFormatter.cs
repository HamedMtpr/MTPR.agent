using MTPR.Agent.Core.Models;

namespace MTPR.Agent.Core.Abstractions.Agents;

/// <summary>
/// Formats tool outcomes as a message the language model can read.
/// </summary>
public interface IToolResultFormatter
{
    /// <summary>
    /// Formats the results of one iteration.
    /// </summary>
    /// <param name="results">Results of the executed tool calls.</param>
    /// <param name="errors">Descriptions of the tool call blocks that could not be used.</param>
    /// <returns>The message to send back to the model.</returns>
    string Format(IReadOnlyList<ToolResult> results, IReadOnlyList<string> errors);
}
