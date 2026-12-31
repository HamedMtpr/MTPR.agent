using System.Text.Json;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Knowledge;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Knowledge;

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

        // Two projects can differ in nothing but the case of a letter, so the one that is written exactly like this comes first.
        var project = graph.Projects
            .Where(candidate => isNamed(candidate, name, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(candidate => isNamed(candidate, name, StringComparison.Ordinal))
            .FirstOrDefault();

        return project is null
            ? new(call.Id, ToolStatus.Failed, $"Project '{name}' was not found. Known projects: {string.Join(", ", graph.Projects.Select(known => known.Name))}")
            : new(call.Id, ToolStatus.Succeeded, JsonSerializer.Serialize(project, serializerOptions));
    }

    private static bool isNamed(ProjectDependencies project, string name, StringComparison comparison) =>
        project.Name.Equals(name, comparison) || project.Path.Equals(name, comparison);
}
