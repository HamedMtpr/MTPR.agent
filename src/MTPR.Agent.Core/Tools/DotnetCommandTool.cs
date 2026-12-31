using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Paths;

namespace MTPR.Agent.Core.Tools;

/// <summary>
/// Base class of tools that run a <c>dotnet</c> verb in the workspace and explain the outcome.
/// </summary>
public abstract class DotnetCommandTool(
    ToolDefinition definition,
    string verb,
    IPathPolicy pathPolicy,
    ICommandRunner commandRunner,
    IApprovalService approvalService,
    string workspaceRoot) : ITool
{
    /// <summary>
    /// Gets the schema shared by the build and test tools.
    /// </summary>
    protected static readonly string TargetSchema =
        """
        {
          "type": "object",
          "properties": {
            "target": { "type": "string" }
          },
          "additionalProperties": false
        }
        """;

    private const int maxListedDiagnostics = 50;

    private static readonly string[] allowedExtensions = [".sln", ".slnx", ".csproj", ".fsproj", ".vbproj"];

    /// <inheritdoc />
    public ToolDefinition Definition { get; } = definition;

    /// <summary>Gets the workspace used for command execution.</summary>
    protected string WorkspaceRoot => workspaceRoot;

    /// <inheritdoc />
    public async Task<ToolResult> ExecuteAsync(ToolCall call, CancellationToken cancellationToken)
    {
        var target = ToolJson.GetOptionalString(call.Arguments, "target", string.Empty);

        if (target.Length > 0 && !allowedExtensions.Contains(Path.GetExtension(target), StringComparer.OrdinalIgnoreCase))
        {
            return new(
                call.Id,
                ToolStatus.Failed,
                $"The target '{target}' must be a solution or project file (.sln, .slnx, .csproj, .fsproj, .vbproj).");
        }

        if (FindProblem(call) is { } problem)
        {
            return new(call.Id, ToolStatus.Failed, problem);
        }

        List<string> arguments = [verb, "--nologo"];

        // The command gets the project that the session keeps as its target. It is found before the command runs, which can move or delete it.
        var place = placeOf(target);

        if (place.Length > 0)
        {
            arguments.Add(Path.GetFullPath(Path.Combine(workspaceRoot, place)));
        }

        Configure(call, arguments);

        var approved = await approvalService.RequestApprovalAsync(
            Definition.Name,
            $"Run 'dotnet {string.Join(' ', arguments)}'.",
            cancellationToken);

        if (!approved)
        {
            return new(call.Id, ToolStatus.Denied, $"The user denied running 'dotnet {verb}'.");
        }

        try
        {
            await PrepareAsync(arguments, cancellationToken);
            var result = await commandRunner.RunAsync("dotnet", arguments, workspaceRoot, cancellationToken);
            var succeeded = await RecordAsync(place, result, cancellationToken);

            return AddDetails(
                new(
                    call.Id,
                    succeeded ? ToolStatus.Succeeded : ToolStatus.Failed,
                    $"Exit code: {result.ExitCode}{Environment.NewLine}{Diagnose(result.Output)}"),
                result.Output);
        }
        finally
        {
            CleanUp();
        }
    }

    /// <summary>Checks the arguments that only this command has, before the user is asked.</summary>
    /// <returns>What is wrong with them, or <see langword="null"/> when they can be passed to <c>dotnet</c>.</returns>
    protected virtual string? FindProblem(ToolCall call) => null;

    /// <summary>Adds the arguments of the call that the user sees before approving.</summary>
    protected virtual void Configure(ToolCall call, List<string> arguments)
    {
    }

    /// <summary>Prepares command arguments after approval.</summary>
    protected virtual Task PrepareAsync(List<string> arguments, CancellationToken cancellationToken) => Task.CompletedTask;

    /// <summary>Records the result, including any asynchronous verification evidence.</summary>
    /// <param name="target">The target, as <see cref="Record"/> receives it.</param>
    /// <param name="result">The command result.</param>
    /// <param name="cancellationToken">Token used to cancel the call.</param>
    /// <returns><c>true</c> when the command achieved its purpose.</returns>
    protected virtual Task<bool> RecordAsync(string target, CommandResult result, CancellationToken cancellationToken) =>
        Task.FromResult(Record(target, result));

    /// <summary>Removes what the command left outside of the workspace, also when it was stopped.</summary>
    protected virtual void CleanUp()
    {
    }

    /// <summary>
    /// Stores the outcome so completion criteria can use it.
    /// </summary>
    /// <param name="target">
    /// The path of the target, relative to the workspace and with every name as the file system keeps it, however the call wrote it.
    /// It is empty when the call named no target.
    /// </param>
    /// <param name="result">The command result.</param>
    /// <returns><c>true</c> when the command achieved its purpose.</returns>
    protected abstract bool Record(string target, CommandResult result);

    /// <summary>
    /// Turns raw output into a short diagnosis for the language model.
    /// </summary>
    /// <param name="output">The raw command output.</param>
    /// <returns>The diagnosis text.</returns>
    protected abstract string Diagnose(string output);

    /// <summary>
    /// Adds the parts of the output that whoever shows the run displays by themselves. The language model does not receive them.
    /// </summary>
    /// <param name="result">The result as the language model receives it.</param>
    /// <param name="output">The raw command output.</param>
    /// <returns>The result with the parts.</returns>
    protected abstract ToolResult AddDetails(ToolResult result, string output);

    /// <summary>
    /// Orders the messages of a compiler for a list that is cut when it is long: the errors come before the warnings.
    /// </summary>
    protected static IReadOnlyList<BuildDiagnostic> List(IEnumerable<BuildDiagnostic> diagnostics) =>
        [.. diagnostics.OrderByDescending(diagnostic => diagnostic.IsError).Take(maxListedDiagnostics)];

    // MSBuild takes a backslash in the path of a project for a separator on every system, so the path policy has to see one as well.
    private string placeOf(string target) =>
        target.Length == 0 ? target : new PathIdentity(workspaceRoot).OfPlace(pathPolicy.Resolve(RepositoryPath.WithSlashes(target)));
}
