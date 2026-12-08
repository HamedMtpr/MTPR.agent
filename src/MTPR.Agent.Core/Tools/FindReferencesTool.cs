using System.Globalization;
using System.Text;
using Microsoft.CodeAnalysis.CSharp;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Knowledge;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Knowledge;
using MTPR.Agent.Core.Paths;

namespace MTPR.Agent.Core.Tools;

/// <summary>
/// Lists the places where a name of a type or a member is declared and used in the code of the workspace.
/// </summary>
/// <param name="finder">Finds the places.</param>
/// <param name="pathPolicy">Confines the searched location to the workspace.</param>
/// <param name="workspaceRoot">The absolute workspace root.</param>
public sealed class FindReferencesTool(IReferenceFinder finder, IPathPolicy pathPolicy, string workspaceRoot) : ITool
{
    private const int maxResults = 100;
    private const string workspaceScope = ".";

    /// <inheritdoc />
    public ToolDefinition Definition { get; } = new(
        "find_references",
        "Finds where a name of a C# type or member is declared and used: 'path:line: role in containing member' and the source line."
        + " The roles are declaration, call, creation, type and use. The name is compared exactly and is not resolved, so two symbols"
        + " with the same name are both listed; comments and strings are not searched. Use it before a symbol is renamed, moved or changed;"
        + " use search_files for text.",
        ToolJson.Schema(
            """
            {
              "type": "object",
              "properties": {
                "name": { "type": "string" },
                "path": { "type": "string" }
              },
              "required": ["name"],
              "additionalProperties": false
            }
            """));

    /// <inheritdoc />
    public async Task<ToolResult> ExecuteAsync(ToolCall call, CancellationToken cancellationToken)
    {
        var name = ToolJson.GetString(call.Arguments, "name").Trim();
        var scope = RepositoryPath.ToRelative(workspaceRoot, pathPolicy.Resolve(ToolJson.GetOptionalString(call.Arguments, "path", workspaceScope)));

        if (!SyntaxFacts.IsValidIdentifier(name))
        {
            return new(
                call.Id,
                ToolStatus.Failed,
                $"'{name}' is not a name. Give the name of a type or a member without its namespace and its containing type, such as 'Validate'.");
        }

        var found = await finder.FindAsync(name, cancellationToken);
        var references = found.References
            .Where(reference => RepositoryPath.IsAtOrBelow(reference.Path, scope))
            .OrderBy(reference => reference.Role != SymbolReferenceRole.Declaration)
            .ThenBy(reference => RepositoryPath.IsTestPath(reference.Path))
            .ThenBy(reference => reference.Path, StringComparer.Ordinal)
            .ThenBy(reference => reference.Line)
            .ToList();

        return new(call.Id, ToolStatus.Succeeded, format(references, found.SkippedFiles));
    }

    private static string format(List<SymbolReference> references, int skippedFiles)
    {
        var builder = new StringBuilder();

        foreach (var reference in references.Take(maxResults))
        {
            builder
                .Append(CultureInfo.InvariantCulture, $"{reference.Path}:{reference.Line}: {reference.Role.ToString().ToLowerInvariant()}")
                .AppendLine(reference.Container.Length == 0 ? string.Empty : $" in {reference.Container}")
                .AppendLine(CultureInfo.InvariantCulture, $"    {reference.Text}");
        }

        if (references.Count == 0)
        {
            builder.AppendLine("No references found.");
        }

        if (references.Count > maxResults)
        {
            builder.AppendLine(CultureInfo.InvariantCulture, $"({references.Count - maxResults} more places; narrow the path.)");
        }

        if (skippedFiles > 0)
        {
            builder.AppendLine(CultureInfo.InvariantCulture, $"({skippedFiles} C# files were not searched because of the limits of the index.)");
        }

        return builder.ToString().TrimEnd();
    }
}
