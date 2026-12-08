using System.Globalization;
using System.Text;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Repositories;
using MTPR.Agent.Core.Engineering;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Paths;

namespace MTPR.Agent.Core.Tools;

/// <summary>
/// Lists the packages that the projects of the workspace reference, with their versions and the files that define them.
/// </summary>
/// <param name="scanner">Lists the files of the workspace.</param>
/// <param name="pathPolicy">Confines the listed location to the workspace.</param>
/// <param name="workspaceRoot">The absolute workspace root.</param>
public sealed class ListPackagesTool(IRepositoryScanner scanner, IPathPolicy pathPolicy, string workspaceRoot) : ITool
{
    private const int maxPackages = 200;
    private const string defaultElement = "PackageReference";
    private const string workspaceScope = ".";

    /// <inheritdoc />
    public ToolDefinition Definition { get; } = new(
        "list_packages",
        "Lists the NuGet packages of the workspace: every package with its versions and the files that define them, such as project files"
        + " and Directory.Packages.props. A project that references a package without a version takes it from a central PackageVersion."
        + " The optional path limits the list to a file or a directory. Use it before update_package.",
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
        var scope = RepositoryPath.ToRelative(workspaceRoot, pathPolicy.Resolve(ToolJson.GetOptionalString(call.Arguments, "path", workspaceScope)));
        var (files, unreadable) = await PackageFiles.ReadAsync(scanner, workspaceRoot, scope, cancellationToken);
        var packages = files
            .SelectMany(file => file.Declarations)
            .GroupBy(declaration => declaration.Name, StringComparer.OrdinalIgnoreCase)
            .OrderBy(package => package.Key, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var builder = new StringBuilder();

        foreach (var package in packages.Take(maxPackages))
        {
            append(builder, package.Key, [.. package]);
        }

        if (packages.Count == 0)
        {
            builder.AppendLine("No package references found.");
        }

        if (packages.Count > maxPackages)
        {
            builder.AppendLine(CultureInfo.InvariantCulture, $"({packages.Count - maxPackages} more packages; narrow the path.)");
        }

        if (unreadable.Count > 0)
        {
            builder.AppendLine(CultureInfo.InvariantCulture, $"({unreadable.Count} file(s) could not be read: {string.Join(", ", unreadable)}.)");
        }

        return new(call.Id, ToolStatus.Succeeded, builder.ToString().TrimEnd());
    }

    private static void append(StringBuilder builder, string name, List<PackageDeclaration> declarations)
    {
        builder.AppendLine(name);

        var versions = declarations
            .Where(declaration => declaration.HasVersion)
            .Select(declaration => $"    {declaration.Version} in {declaration.File}{(declaration.Element == defaultElement ? string.Empty : $" ({declaration.Element})")}")
            .Distinct(StringComparer.Ordinal);

        foreach (var version in versions)
        {
            builder.AppendLine(version);
        }

        var users = declarations
            .Where(declaration => !declaration.HasVersion)
            .Select(declaration => declaration.File)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        if (users.Count > 0)
        {
            builder.AppendLine(CultureInfo.InvariantCulture, $"    referenced without a version in {string.Join(", ", users)}");
        }
    }
}
