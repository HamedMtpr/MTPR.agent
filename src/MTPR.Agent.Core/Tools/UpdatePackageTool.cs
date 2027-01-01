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
/// A version that an MSBuild property holds is changed where the property is set. That upgrades every package with this property.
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
        var scope = new PathIdentity(workspaceRoot).OfPlace(pathPolicy.Resolve(ToolJson.GetOptionalString(call.Arguments, "path", workspaceScope)));

        if (!namePattern().IsMatch(name))
        {
            return failed(call, $"'{name}' is not a package identifier.");
        }

        if (!versionPattern().IsMatch(version))
        {
            return failed(call, $"'{version}' is not a package version. Give a version such as '8.0.1' or a version range such as '[8.0,9.0)'.");
        }

        // The path says where a file may change. What sets the property of a version, and who else uses it, can stand in any file.
        var (files, unreadable) = await PackageFiles.ReadAsync(scanner, workspaceRoot, workspaceScope, cancellationToken);
        var versions = new PackageVersionPlaces(files.SelectMany(file => PackageCatalog.ReadProperties(file.Path, file.Content.Text)));
        var declarations = files
            .SelectMany(file => file.Declarations)
            .Where(declaration => declaration.HasVersion)
            .ToLookup(declaration => declaration.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        var places = declarations[true]
            .SelectMany(versions.Of)
            .Where(place => isBelowPath(place.File))
            .DistinctBy(placeOf)
            .ToList();
        var untouched = declarations[true]
            .Where(declaration => isBelowPath(declaration.File) && !versions.Of(declaration).Any(place => isBelowPath(place.File)))
            .ToList();
        var changes = files
            .Select(file => (File: file, Places: places.Where(place => place.File == file.Path && place.Version != version).ToList()))
            .Where(file => file.Places.Count > 0)
            .ToList();

        if (changes.Count == 0)
        {
            return failed(
                call,
                untouched.Count > 0
                    ? explainProperty(untouched[0], versions.Of(untouched[0]))
                    : explainNothingToChange(name, version, places.Count > 0, [.. unreadable.Where(isBelowPath)]));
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

        var changed = changes.SelectMany(file => file.Places).ToList();
        var changedPlaces = changed.Select(placeOf).ToHashSet();

        // Another package gets the new version as well when it takes its own from a property that is changed.
        var upgrades = changed
            .Concat(declarations[false].SelectMany(versions.Of).Where(place => changedPlaces.Contains(placeOf(place))))
            .GroupBy(place => place.Name, StringComparer.OrdinalIgnoreCase)
            .SelectMany(package => package.Select(place => new PackageUpgrade(package.Key, place.Version, version)))
            .Distinct()
            .ToList();
        var declared = upgrades[0].Name;
        var others = join(upgrades.Select(upgrade => upgrade.Name).Where(other => other != declared));
        var summary =
            $"package '{declared}' from {join(changed.Select(place => place.Version))} to {version} in {join(changed.Select(place => place.File))}."
            + (others.Length == 0 ? string.Empty : $" The same property also holds the version of {others}.");
        var fileChanges = rewritten.Select(file => FileChanges.Modified(file.File.Path, file.File.Content.Text, file.Text)).ToList();
        var approved = await approvalService.RequestApprovalAsync(Definition.Name, $"Change {summary}", fileChanges, cancellationToken);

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

        upgrades.ForEach(session.RecordPackageUpgrade);

        var note = untouched.Count == 0
            ? string.Empty
            : $" The version in {join(untouched.Select(declaration => declaration.File))} is the value of an MSBuild property and was not changed.";

        return new(
            call.Id,
            ToolStatus.Succeeded,
            $"Changed {summary}{note} Build and run the tests to see whether the code works with the new version.")
        {
            Changes = fileChanges
        };

        bool isBelowPath(string file) => RepositoryPath.IsAtOrBelow(file, scope);
    }

    private static (string File, int Position) placeOf(PackageDeclaration declaration) => (declaration.File, declaration.VersionPosition);

    private static string join(IEnumerable<string> texts) => string.Join(", ", texts.Distinct(StringComparer.Ordinal));

    private static string explainProperty(PackageDeclaration declaration, IReadOnlyList<PackageDeclaration> places)
    {
        var advice = places.Count == 0
            ? "Change the value of the property with edit_file."
                + " When the task has to record the upgrade, write the present version there in plain text instead and repeat the call."
            : $"It is set in {join(places.Select(place => place.File))}, which the path leaves out. Repeat the call without the path.";

        return $"The version of '{declaration.Name}' is the value of an MSBuild property: {declaration.Version} in {declaration.File}. {advice}";
    }

    private static string explainNothingToChange(string name, string version, bool isDefined, IReadOnlyList<string> unreadable)
    {
        if (isDefined)
        {
            return $"Package '{name}' already has version {version}.";
        }

        var skipped = unreadable.Count == 0 ? string.Empty : $" {unreadable.Count} file(s) could not be read: {string.Join(", ", unreadable)}.";

        return $"No file defines a version of package '{name}' here. list_packages shows the packages and the files that define their versions.{skipped}";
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
