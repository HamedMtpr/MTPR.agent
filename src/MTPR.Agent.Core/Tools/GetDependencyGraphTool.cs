using System.Text.Json;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Knowledge;
using MTPR.Agent.Core.Models;

namespace MTPR.Agent.Core.Tools;

/// <summary>
/// Returns the dependency graph of the projects, or the dependencies and dependents of one project.
/// </summary>
/// <param name="analyzer">Builds the dependency graph.</param>
public sealed class GetDependencyGraphTool(IDependencyGraphAnalyzer analyzer) : ITool
{
    private static readonly JsonSerializerOptions serializerOptions = new(JsonSerializerDefaults.Web);

    /// <inheritdoc />
    public ToolDefinition Definition { get; } = new(
        "get_dependency_graph",
        "Returns the project references as JSON: every project in build order with its direct and transitive dependencies and dependents,"
        + " its layer, missing references and packages, and a dependency cycle when there is one."
        + " With a project name or path only that project is returned; its transitive dependents are the projects that a change affects.",
        ToolJson.Schema(
            """
            {
              "type": "object",
              "properties": {
                "project": { "type": "string" }
              },
              "additionalProperties": false
            }
            """));

    /// <inheritdoc />
    public async Task<ToolResult> ExecuteAsync(ToolCall call, CancellationToken cancellationToken)
    {
        var graph = await analyzer.AnalyzeAsync(cancellationToken);
        var name = ToolJson.GetOptionalString(call.Arguments, "project", string.Empty).Replace('\\', '/');

        if (name.Length == 0)
        {
            return new(call.Id, ToolStatus.Succeeded, JsonSerializer.Serialize(graph, serializerOptions));
        }

        var project = graph.Projects.FirstOrDefault(candidate =>
            candidate.Name.Equals(name, StringComparison.OrdinalIgnoreCase)
            || candidate.Path.Equals(name, StringComparison.OrdinalIgnoreCase));

        return project is null
            ? new(call.Id, ToolStatus.Failed, $"Project '{name}' was not found. Known projects: {string.Join(", ", graph.Projects.Select(known => known.Name))}")
            : new(call.Id, ToolStatus.Succeeded, JsonSerializer.Serialize(project, serializerOptions));
    }
}
