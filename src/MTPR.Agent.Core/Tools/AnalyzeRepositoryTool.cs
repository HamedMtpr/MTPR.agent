using System.Text.Json;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Repositories;
using MTPR.Agent.Core.Models;

namespace MTPR.Agent.Core.Tools;

/// <summary>
/// Returns a structured JSON description of a .NET repository in the workspace.
/// </summary>
public sealed class AnalyzeRepositoryTool(IPathPolicy pathPolicy, IRepositoryAnalyzer repositoryAnalyzer) : ITool
{
    private static readonly JsonSerializerOptions serializerOptions = new(JsonSerializerDefaults.Web);

    /// <inheritdoc />
    public ToolDefinition Definition { get; } = new(
        "analyze_repository",
        "Describes a .NET repository: solutions, projects, dependencies, test projects, file tree, git state and declared types.",
        ToolJson.Schema(
            """
            {
              "type": "object",
              "properties": {
                "path": { "type": "string" }
              },
              "additionalProperties": false
            }
            """));

    /// <inheritdoc />
    public async Task<ToolResult> ExecuteAsync(ToolCall call, CancellationToken cancellationToken)
    {
        var path = pathPolicy.Resolve(ToolJson.GetOptionalString(call.Arguments, "path", "."));

        if (!Directory.Exists(path))
        {
            throw new DirectoryNotFoundException($"Directory not found: {path}");
        }

        var repository = await repositoryAnalyzer.AnalyzeAsync(path, cancellationToken);

        return new(call.Id, ToolStatus.Succeeded, JsonSerializer.Serialize(repository, serializerOptions));
    }
}
