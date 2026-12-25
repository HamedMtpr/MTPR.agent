using System.Globalization;
using System.Text;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Coding;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Coding;

namespace MTPR.Agent.Core.Tools;

/// <summary>
/// Builds the solution or a project and reports the compilation errors.
/// </summary>
public sealed class BuildProjectTool(
    IPathPolicy pathPolicy,
    ICommandRunner commandRunner,
    IApprovalService approvalService,
    string workspaceRoot,
    CodingSession session,
    IBuildDiagnosticParser parser) : DotnetCommandTool(
        new(
            "build_project",
            "Runs 'dotnet build' and lists compilation errors. The optional target is a solution or project path. Requires user approval.",
            ToolJson.Schema(TargetSchema)),
        "build",
        pathPolicy,
        commandRunner,
        approvalService,
        workspaceRoot)
{
    private const int maxDiagnostics = 30;

    /// <inheritdoc />
    protected override bool Record(string target, CommandResult result)
    {
        var succeeded = result.ExitCode == 0;

        session.RecordBuild(succeeded, target);

        return succeeded;
    }

    /// <inheritdoc />
    protected override string Diagnose(string output)
    {
        var errors = parser.Parse(output).Where(diagnostic => diagnostic.IsError).ToList();

        if (errors.Count == 0)
        {
            return output.Length > 0 ? output : "No compilation errors.";
        }

        var builder = new StringBuilder().AppendLine(CultureInfo.InvariantCulture, $"{errors.Count} compilation error(s):");

        foreach (var error in errors.Take(maxDiagnostics))
        {
            builder.AppendLine(error.ToString());
        }

        return builder.ToString().TrimEnd();
    }

    /// <inheritdoc />
    protected override ToolResult AddDetails(ToolResult result, string output) => result with { Diagnostics = List(parser.Parse(output)) };
}
