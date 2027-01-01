using System.Collections.Frozen;
using System.Text.Json;
using MTPR.Agent.Core.Models.Repositories;
using MTPR.Agent.Core.Models.Security;
using MTPR.Agent.Core.Paths;
using MTPR.Agent.Core.Tools;

namespace MTPR.Agent.Core.Security;

/// <summary>
/// Knows what the calls of the built-in tools do, and which part of a call the pattern of a permission rule is compared with.
/// </summary>
internal static class ToolAccessCatalog
{
    private const string gitTool = "git";
    private const string commandTool = "run_command";
    private const string moveTool = "move_file";
    private const string targetArgument = "target";

    private static readonly FrozenDictionary<string, ToolAccess> builtIn = new Dictionary<string, ToolAccess>(StringComparer.Ordinal)
    {
        ["list_directory"] = ToolAccess.Read,
        ["read_file"] = ToolAccess.Read,
        ["search_files"] = ToolAccess.Read,
        ["analyze_repository"] = ToolAccess.Read,
        ["generate_commit_message"] = ToolAccess.Read,
        ["find_untested_code"] = ToolAccess.Read,
        ["list_packages"] = ToolAccess.Read,
        ["search_code"] = ToolAccess.Read,
        ["find_symbols"] = ToolAccess.Read,
        ["find_references"] = ToolAccess.Read,
        ["describe_architecture"] = ToolAccess.Read,
        ["get_dependency_graph"] = ToolAccess.Read,
        ["search_documentation"] = ToolAccess.Read,
        ["recall"] = ToolAccess.Read,
        ["write_file"] = ToolAccess.Write,
        ["edit_file"] = ToolAccess.Write,
        [moveTool] = ToolAccess.Write,
        ["delete_file"] = ToolAccess.Write,
        ["update_package"] = ToolAccess.Write,
        [gitTool] = ToolAccess.Write,
        [commandTool] = ToolAccess.Execute,
        ["build_project"] = ToolAccess.Execute,
        ["run_tests"] = ToolAccess.Execute,
        ["evaluate_project"] = ToolAccess.Execute,
        ["update_plan"] = ToolAccess.State,
        ["record_progress"] = ToolAccess.State,
        ["review_code"] = ToolAccess.State,

        // The verification of a change runs no command and changes nothing by itself. Its steps are decided one by one, as calls of their own.
        [VerifyChangeTool.Name] = ToolAccess.State,
        ["complete_task"] = ToolAccess.State,
        ["prepare_pull_request"] = ToolAccess.State,
        ["remember"] = ToolAccess.State
    }.ToFrozenDictionary(StringComparer.Ordinal);

    // What every change of code needs. The first two change text that the user sees, and the others run what the project itself defines.
    // Whatever is missing here asks the user in the automatic mode, so that a tool that comes later is not taken for safe by mistake.
    private static readonly FrozenSet<string> routine =
        new[] { "write_file", "edit_file", "build_project", "run_tests", "evaluate_project" }.ToFrozenSet(StringComparer.Ordinal);

    // The argument of these tools that names the file or the directory that a call is about.
    private static readonly FrozenDictionary<string, string> pathArguments = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["list_directory"] = "path",
        ["read_file"] = "path",
        ["search_files"] = "path",
        ["analyze_repository"] = "path",
        ["find_untested_code"] = "path",
        ["list_packages"] = "path",
        ["write_file"] = "path",
        ["edit_file"] = "path",
        ["delete_file"] = "path",
        ["update_package"] = "path",
        ["build_project"] = targetArgument,
        ["run_tests"] = targetArgument,
        [VerifyChangeTool.Name] = targetArgument
    }.ToFrozenDictionary(StringComparer.Ordinal);

    /// <returns>What a call does. A tool that is not built in is a tool of an extension, or it is not known.</returns>
    public static ToolAccess Classify(string tool, JsonElement arguments, IReadOnlySet<string> workspaceChangingTools)
    {
        if (tool == gitTool && GitTool.ReadOnlyOperations.Contains(textOf(arguments, "operation")))
        {
            return ToolAccess.Read;
        }

        if (builtIn.TryGetValue(tool, out var access))
        {
            return access;
        }

        return workspaceChangingTools.Contains(tool) ? ToolAccess.Write : ToolAccess.Extension;
    }

    /// <summary>
    /// Determines whether a call asks the user for approval by itself, with a description of what it is about to do.
    /// The built-in tools that change files or run commands do. Whether a tool of an extension asks is not known.
    /// </summary>
    public static bool AsksItself(string tool, ToolAccess access) =>
        access is ToolAccess.Write or ToolAccess.Execute && builtIn.ContainsKey(tool);

    /// <summary>
    /// Determines whether the calls of a tool belong to every change of code and are safe enough to run without asking in the automatic mode.
    /// </summary>
    public static bool IsRoutine(string tool) => routine.Contains(tool);

    /// <returns>
    /// What the pattern of a rule is compared with: the paths that a file tool names, relative to the workspace root, together with the places
    /// that links on their way lead to, the command line of a command, or the operation of the Git tool. Other calls have no subject.
    /// </returns>
    public static ToolSubjects SubjectsOf(string tool, JsonElement arguments, string workspaceRoot)
    {
        if (tool == commandTool)
        {
            return new(false, [textOf(arguments, "command")]);
        }

        if (tool == gitTool)
        {
            return new(false, [textOf(arguments, "operation")]);
        }

        if (tool == moveTool)
        {
            return new(true, [.. namesOf(workspaceRoot, textOf(arguments, "source")), .. namesOf(workspaceRoot, textOf(arguments, "destination"))]);
        }

        if (!pathArguments.TryGetValue(tool, out var argument))
        {
            return new(false, []);
        }

        var path = textOf(arguments, argument);

        // The tools that take a target read a backslash as MSBuild does, on every system. A rule has to hold for the project that they reach.
        return new(true, namesOf(workspaceRoot, argument == targetArgument ? RepositoryPath.WithSlashes(path) : path));
    }

    /// <returns>The paths of a changed file that the pattern of a rule is compared with: where it is, where it was, and where links on the way lead.</returns>
    public static ToolSubjects SubjectsOf(FileChange change, string workspaceRoot) =>
        new(true, [.. namesOf(workspaceRoot, change.Path), .. change.OldPath is null ? [] : namesOf(workspaceRoot, change.OldPath)]);

    // A link gives the place behind it a second name. A rule for the one name holds for the other as well, because both reach the same file.
    private static string[] namesOf(string workspaceRoot, string path)
    {
        var named = RelativePath(workspaceRoot, path);

        try
        {
            var full = Path.GetFullPath(Path.Combine(workspaceRoot, path));

            // Every tool refuses a path outside of the workspace for its name, so nobody looks there for links before that. On Windows the look
            // alone would sign the user in to the server that the path names.
            if (!RepositoryPath.IsInside(workspaceRoot, full))
            {
                return [named];
            }

            var place = RelativePath(PhysicalPath.Resolve(workspaceRoot), PhysicalPath.Resolve(full));

            return place == named ? [named] : [named, place];
        }
        catch (Exception exception) when (exception is ArgumentException or IOException or UnauthorizedAccessException)
        {
            // No path has this name, or its links lead nowhere. A tool reaches no file through it, so the name is all that there is to compare.
            return [named];
        }
    }

    // The arguments are read before they are validated, so nothing about them can be taken for granted.
    private static string textOf(JsonElement arguments, string name) =>
        arguments.ValueKind == JsonValueKind.Object && arguments.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()!
            : string.Empty;

    /// <returns>The path relative to the workspace root with forward slashes, where <c>.</c> is the root itself; a path outside of it stays absolute.</returns>
    public static string RelativePath(string workspaceRoot, string path)
    {
        string full;

        try
        {
            full = Path.GetFullPath(Path.Combine(workspaceRoot, path));
        }
        catch (Exception exception) when (exception is ArgumentException or PathTooLongException)
        {
            // A path that no file can have names no file, so no rule for a path describes it.
            return string.Empty;
        }

        return GlobPattern.NormalizePath(RepositoryPath.IsInside(workspaceRoot, full) ? RepositoryPath.ToRelative(workspaceRoot, full) : full);
    }
}

/// <summary>
/// The parts of a tool call that the pattern of a permission rule is compared with.
/// </summary>
/// <param name="ArePaths">Whether the values are paths, which a pattern matches segment by segment.</param>
/// <param name="Values">The values. An empty list means that a pattern describes no call of the tool.</param>
internal sealed record ToolSubjects(bool ArePaths, IReadOnlyList<string> Values);
