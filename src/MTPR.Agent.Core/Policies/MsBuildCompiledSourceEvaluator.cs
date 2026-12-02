using System.Text.Json;
using System.ComponentModel;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Coding;
using MTPR.Agent.Core.Paths;

namespace MTPR.Agent.Core.Policies;

/// <summary>
/// Queries MSBuild for evaluated compile items after explicit approval.
/// </summary>
public sealed class MsBuildCompiledSourceEvaluator(ICommandRunner runner, IApprovalService approval) : ICompiledSourceEvaluator
{
    /// <inheritdoc />
    public async Task<IReadOnlySet<string>?> EvaluateAsync(string workspaceRoot, string project, CancellationToken cancellationToken)
    {
        if (!await approval.RequestApprovalAsync("evaluate_project",
                $"Evaluate MSBuild compile items in '{project}'.",
                cancellationToken))
        {
            return null;
        }

        var fullProject = Path.GetFullPath(Path.Combine(workspaceRoot, project));
        return await evaluateProjectAsync(workspaceRoot, fullProject, null, new HashSet<string>(StringComparer.OrdinalIgnoreCase), cancellationToken);
    }

    private async Task<IReadOnlySet<string>?> evaluateProjectAsync(
        string workspaceRoot, string project, string? requiredFramework, HashSet<string> visited, CancellationToken cancellationToken)
    {
        if (!visited.Add(project))
        {
            return null;
        }

        var initial = await evaluateAsync(workspaceRoot, project, null, cancellationToken);
        if (initial is null)
        {
            return null;
        }

        var (frameworks, framework, files, references) = initial.Value;
        if (requiredFramework is not null && (frameworks.Length > 0 || framework != requiredFramework))
        {
            return null;
        }

        if (frameworks.Length > 0)
        {
            files.Clear();
        }
        foreach (var targetFramework in frameworks)
        {
            var evaluated = await evaluateAsync(workspaceRoot, project, targetFramework, cancellationToken);
            if (evaluated is null || evaluated.Value.References.Count > 0)
            {
                return null;
            }

            files.UnionWith(evaluated.Value.Files);
        }

        foreach (var reference in references)
        {
            if (frameworks.Length > 0 || framework.Length == 0)
            {
                return null;
            }

            var sources = await evaluateProjectAsync(workspaceRoot, reference, framework, visited, cancellationToken);
            if (sources is null)
            {
                return null;
            }

            files.UnionWith(sources);
        }

        visited.Remove(project);
        return files;
    }

    private async Task<(string[] Frameworks, string Framework, HashSet<string> Files, List<string> References)?> evaluateAsync(
        string workspaceRoot, string project, string? framework, CancellationToken cancellationToken)
    {
        List<string> arguments = ["msbuild", project, "-nologo", "-getProperty:TargetFrameworks,TargetFramework,BuildProjectReferences", "-getItem:Compile,ProjectReference"];
        if (framework is not null)
        {
            arguments.Add($"-property:TargetFramework={framework}");
        }

        Models.CommandResult result;
        try
        {
            result = await runner.RunAsync("dotnet", arguments, workspaceRoot, cancellationToken);
        }
        catch (Exception exception) when (exception is Win32Exception or IOException)
        {
            return null;
        }
        if (result.ExitCode != 0)
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(result.Output);
            var root = document.RootElement;
            var properties = root.GetProperty("Properties");
            var frameworks = (properties.GetProperty("TargetFrameworks").GetString() ?? throw new JsonException()).
                Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            var targetFramework = properties.GetProperty("TargetFramework").GetString() ?? throw new JsonException();
            var files = root.GetProperty("Items").GetProperty("Compile").EnumerateArray().
                Select(item => RepositoryPath.ToRelative(workspaceRoot, item.GetProperty("FullPath").GetString() ?? throw new JsonException())).
                ToHashSet(StringComparer.OrdinalIgnoreCase);
            List<string> references = [];
            if (string.Equals(properties.GetProperty("BuildProjectReferences").GetString(), "true", StringComparison.OrdinalIgnoreCase))
            {
                foreach (var reference in root.GetProperty("Items").GetProperty("ProjectReference").EnumerateArray())
                {
                    if (reference.TryGetProperty("BuildReference", out var buildReference) &&
                        string.Equals(buildReference.GetString(), "false", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    string[] unsupported = ["Targets", "AdditionalProperties", "SetConfiguration", "SetPlatform", "SetTargetFramework", "GlobalPropertiesToRemove", "SkipGetTargetFrameworkProperties"];
                    if (unsupported.Any(name => reference.TryGetProperty(name, out var value) && !string.IsNullOrEmpty(value.GetString())))
                    {
                        return null;
                    }

                    references.Add(Path.GetFullPath(reference.GetProperty("FullPath").GetString() ?? throw new JsonException()));
                }
            }

            return (frameworks, targetFramework, files, references);
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException or KeyNotFoundException or ArgumentException)
        {
            return null;
        }
    }
}
