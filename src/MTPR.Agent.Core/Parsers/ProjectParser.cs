using System.Xml.Linq;
using MTPR.Agent.Core.Abstractions.Repositories;
using MTPR.Agent.Core.Models.Repositories;
using MTPR.Agent.Core.Paths;

namespace MTPR.Agent.Core.Parsers;

/// <summary>
/// Reads MSBuild project files without evaluating them.
/// </summary>
public sealed class ProjectParser : IProjectParser
{
    private static readonly string[] testPackagePrefixes = ["Microsoft.NET.Test.Sdk", "xunit", "NUnit", "MSTest"];

    /// <inheritdoc />
    public async Task<ProjectInfo> ParseAsync(string root, string relativePath, CancellationToken cancellationToken)
    {
        var fullPath = Path.Combine(root, relativePath);
        var directory = Path.GetDirectoryName(fullPath)!;
        var document = XDocument.Parse(await File.ReadAllTextAsync(fullPath, cancellationToken));

        var packages = document.
            Descendants("PackageReference").
            Select(element => new PackageReferenceInfo(
                (string)element.Attribute("Include")!,
                (string?)element.Attribute("Version"))).
            ToList();

        var projectReferences = document.
            Descendants("ProjectReference").
            Select(element => RepositoryPath.Resolve(root, directory, (string)element.Attribute("Include")!)).
            ToList();

        var compileRemoves = document.
            Descendants("Compile").
            Where(element => !element.AncestorsAndSelf().Any(ancestor => ancestor.Attribute("Condition") is not null)).
            Select(element => (string?)element.Attribute("Remove")).
            OfType<string>().
            SelectMany(value => value.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)).
            Select(pattern => pattern.Replace('\\', '/')).
            ToList();

        return new(
            relativePath,
            Path.GetFileNameWithoutExtension(fullPath),
            readFrameworks(document),
            readProperty(document, "OutputType") ?? "Library",
            isTestProject(document, packages),
            packages,
            projectReferences,
            compileRemoves);
    }

    private static string? readProperty(XDocument document, string name) =>
        document.Descendants(name).Select(element => element.Value.Trim()).FirstOrDefault();

    private static string[] readFrameworks(XDocument document) =>
        (readProperty(document, "TargetFrameworks") ?? readProperty(document, "TargetFramework") ?? string.Empty).
            Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static bool isTestProject(XDocument document, List<PackageReferenceInfo> packages) =>
        string.Equals(readProperty(document, "IsTestProject"), "true", StringComparison.OrdinalIgnoreCase)
        || packages.Any(package => testPackagePrefixes.Any(
            prefix => package.Name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)));
}
