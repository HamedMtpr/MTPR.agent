using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Knowledge;
using MTPR.Agent.Core.Formatters;
using MTPR.Agent.Core.Models;

namespace MTPR.Agent.Core.Tools;

/// <summary>
/// Describes the structure of the workspace: its projects in dependency order and its namespaces.
/// </summary>
/// <param name="analyzer">Describes the structure of the workspace.</param>
public sealed class DescribeArchitectureTool(IArchitectureAnalyzer analyzer) : ITool
{
    /// <inheritdoc />
    public ToolDefinition Definition { get; } = new(
        "describe_architecture",
        "Describes the structure of the workspace: the projects in dependency order with their role, target frameworks, dependencies and packages,"
        + " and every namespace with its number of types, its projects and the namespaces it imports.",
        ToolJson.Schema(
            """
            {
              "type": "object",
              "properties": {},
              "additionalProperties": false
            }
            """));

    /// <inheritdoc />
    public async Task<ToolResult> ExecuteAsync(ToolCall call, CancellationToken cancellationToken)
    {
        var description = ArchitectureFormatter.Format(await analyzer.AnalyzeAsync(cancellationToken), detailed: true);

        return new(call.Id, ToolStatus.Succeeded, description.Length == 0 ? "No projects and no C# types were found." : description);
    }
}
