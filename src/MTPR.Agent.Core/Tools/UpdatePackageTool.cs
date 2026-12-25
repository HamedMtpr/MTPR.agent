using System.Text.RegularExpressions;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Repositories;
using MTPR.Agent.Core.Engineering;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Paths;

namespace MTPR.Agent.Core.Tools;

/// <summary>
/// Changes the version of a package in the files that define it after the user approves, and records the upgrade as evidence of the task.
/// Only the version is rewritten, so the files keep their form. No file is changed unless every place of the package can be changed.
/// </summary>
/// <param name="scanner">Lists the files of the workspace.</param>
/// <param name="pathPolicy">Confines the changed location to the workspace.</param>
/// <param name="approvalService">Asks the user before the files are changed.</param>
/// <param name="session">Receives the upgrade.</param>
/// <param name="workspaceRoot">The absolute workspace root.</param>
public sealed partial class UpdatePackageTool(
    IRepositoryScanner scanner,
    IPathPolicy pathPolicy,
    IApprovalService approvalService,
    CodingSession session,
    string workspaceRoot) : ITool
{
    private const string workspaceScope = ".";

    /// <inheritdoc />
    public ToolDefinition Definition { get; } = new(
        "update_package",
        "Changes the version of a NuGet package in every file that defines it: project files, Directory.Packages.props and other MSBuild files."
        + " The optional path limits the change to a file or a directory. Only the version is rewritten. Build and run the tests afterwards."
        + " Requires user approval.",
        ToolJson.Schema(
            """
            {
              "type": "object",
              "properties": {
                "name": { "type": "string" },
                "version": { "type": "string" },
                "path": { "type": "string" }
              },
              "required": ["name", "version"],
              "additionalProperties": false
            }
            """));

    /// <inheritdoc />
    public async Task<ToolResult> ExecuteAsync(ToolCall call, CancellationToken cancellationToken)
    {
        var name = ToolJson.GetString(call.Arguments, "name").Trim();
        var version = ToolJson.GetString(call.Arguments, "version").Trim();
        var scope = RepositoryPath.ToRelative(workspaceRoot, pathPolicy.Resolve(ToolJson.GetOptionalString(call.Arguments, "path", workspaceScope)));

        if (!namePattern().IsMatch(name))
        {
            return failed(call, $"'{name}' is not a package identifier.");
        }

        if (!versionPattern().IsMatch(version))
        {
            return failed(call, $"'{version}' is not a package version. Give a version such as '8.0.1' or a version range such as '[8.0,9.0)'.");
        }

        var (files, unreadable) = await PackageFiles.ReadAsync(scanner, workspaceRoot, scope, cancellationToken);
        var defined = files
            .Select(file => (File: file, Places: places(file, name)))
            .Where(file => file.Places.Count > 0)
            .ToList();
        var byProperty = defined.SelectMany(file => file.Places).Where(place => place.UsesProperty).ToList();
        var changes = defined
            .Select(file => (file.File, Places: file.Places.Where(place => !place.UsesProperty && place.Version != version).ToList()))
            .Where(file => file.Places.Count > 0)
            .ToList();

        if (changes.Count == 0)
        {
            return failed(call, explainNothingToChange(name, version, defined.Count, byProperty, unreadable));
        }

        List<(PackageFile File, string Text)> rewritten = [];

        foreach (var (file, filePlaces) in changes)
        {
            var text = rewrite(file.Content.Text, filePlaces, version);

            if (text is null)
            {
                return failed(
                    call,
                    $"The version of '{name}' in '{file.Path}' is written in a form that cannot be changed in place. Change it with edit_file. No file was changed.");
            }

            rewritten.Add((file, text));
        }

        var declared = changes[0].Places[0].Name;
        var before = changes.SelectMany(file => file.Places).Select(place => place.Version).Distinct(StringComparer.Ordinal).ToList();
        var changedFiles = string.Join(", ", changes.Select(file => file.File.Path));
        var fileChanges = rewritten.Select(file => FileChanges.Modified(file.File.Path, file.File.Content.Text, file.Text)).ToList();
        var approved = await approvalService.RequestApprovalAsync(
            Definition.Name,
            $"Change package '{declared}' from {string.Join(", ", before)} to {version} in {changedFiles}.",
            fileChanges,
            cancellationToken);

        if (!approved)
        {
            return new(call.Id, ToolStatus.Denied, $"The user denied changing the version of '{declared}'.");
        }

        // Every file is looked at before the first one is written, so that the call changes all of them or none.
        var outdated = rewritten
            .Select(file => file.File)
            .FirstOrDefault(file => ContentIdentity.Of(Path.Combine(workspaceRoot, file.Path)) != file.Content.Identity);

        if (outdated is not null)
        {
            return FileChanges.Outdated(call, outdated.Path);
        }

        foreach (var (file, text) in rewritten)
        {
            await file.Content.WriteAsync(Path.Combine(workspaceRoot, file.Path), text, cancellationToken);
        }

        before.ForEach(from => session.RecordPackageUpgrade(new(declared, from, version)));

        var note = byProperty.Count == 0
            ? string.Empty
            : $" The version in {string.Join(", ", byProperty.Select(place => place.File).Distinct(StringComparer.Ordinal))} is the value of an MSBuild property and was not changed.";

        return new(
            call.Id,
            ToolStatus.Succeeded,
            $"Changed package '{declared}' from {string.Join(", ", before)} to {version} in {changedFiles}.{note}"
            + " Build and run the tests to see whether the code works with the new version.")
        {
            Changes = fileChanges
        };
    }

    private static List<PackageDeclaration> places(PackageFile file, string name) =>
        [.. file.Declarations.Where(declaration => declaration.HasVersion && declaration.Name.Equals(name, StringComparison.OrdinalIgnoreCase))];

    private static string explainNothingToChange(
        string name,
        string version,
        int definingFiles,
        List<PackageDeclaration> byProperty,
        IReadOnlyList<string> unreadable)
    {
        if (definingFiles == 0)
        {
            var skipped = unreadable.Count == 0 ? string.Empty : $" {unreadable.Count} file(s) could not be read: {string.Join(", ", unreadable)}.";

            return $"No file defines a version of package '{name}' here. list_packages shows the packages and the files that define their versions.{skipped}";
        }

        return byProperty.Count > 0
            ? $"The version of '{name}' is the value of an MSBuild property: {byProperty[0].Version} in {byProperty[0].File}. Change the value of the property with edit_file."
            : $"Package '{name}' already has version {version}.";
    }

    // The places are changed from the last one to the first one, so that the positions of the earlier places stay valid.
    private static string? rewrite(string text, List<PackageDeclaration> filePlaces, string version)
    {
        var rewritten = text;

        foreach (var place in filePlaces.OrderByDescending(place => place.VersionPosition))
        {
            if (PackageCatalog.SetVersion(rewritten, place, version) is not { } changed)
            {
                return null;
            }

            rewritten = changed;
        }

        return rewritten;
    }

    private static ToolResult failed(ToolCall call, string message) => new(call.Id, ToolStatus.Failed, message);

    [GeneratedRegex(@"^[A-Za-z0-9_][A-Za-z0-9_.\-]{0,99}$")]
    private static partial Regex namePattern();

    // A version or a version range, never an MSBuild expression.
    [GeneratedRegex(@"^(?=.*[0-9*])[0-9A-Za-z.\-+*\[\](), ]{1,64}$")]
    private static partial Regex versionPattern();
}
