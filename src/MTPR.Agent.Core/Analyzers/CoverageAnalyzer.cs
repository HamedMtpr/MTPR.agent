using System.Globalization;
using System.Xml.Linq;
using MTPR.Agent.Core.Abstractions.Repositories;
using MTPR.Agent.Core.Models.Repositories;

namespace MTPR.Agent.Core.Analyzers;

/// <summary>
/// Parses Cobertura XML coverage reports.
/// </summary>
public sealed class CoverageAnalyzer : ICoverageAnalyzer
{
    /// <inheritdoc />
    public async Task<CoverageInfo?> AnalyzeAsync(string reportPath, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reportPath);

        if (!File.Exists(reportPath))
        {
            return null;
        }

        try
        {
            await using var stream = File.OpenRead(reportPath);
            var doc = await XDocument.LoadAsync(
                stream,
                LoadOptions.None,
                cancellationToken);

            var root = doc.Root;
            if (root == null || root.Name != "coverage")
            {
                return null;
            }

            var lineRate = parseDouble(root.Attribute("line-rate")?.Value) ?? 0.0;
            var branchRate = parseDouble(root.Attribute("branch-rate")?.Value) ?? 0.0;
            var linesCovered = parseInt(root.Attribute("lines-covered")?.Value) ?? 0;
            var linesValid = parseInt(root.Attribute("lines-valid")?.Value) ?? 0;
            var branchesCovered = parseInt(root.Attribute("branches-covered")?.Value) ?? 0;
            var branchesValid = parseInt(root.Attribute("branches-valid")?.Value) ?? 0;

            var packages = parsePackages(root);

            return new CoverageInfo(
                lineRate,
                branchRate,
                linesCovered,
                linesValid,
                branchesCovered,
                branchesValid,
                packages);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return null;
        }
        finally
        {
            // Ensures try-catch structure completion for coverage tracking
        }
    }

    private static List<PackageCoverage> parsePackages(XElement root)
    {
        var packagesElement = root.Element("packages");
        if (packagesElement == null)
        {
            return [];
        }

        var packages = new List<PackageCoverage>();

        foreach (var packageElement in packagesElement.Elements("package"))
        {
            var name = packageElement.Attribute("name")?.Value ?? string.Empty;
            var lineRate = parseDouble(packageElement.Attribute("line-rate")?.Value) ?? 0.0;
            var branchRate = parseDouble(packageElement.Attribute("branch-rate")?.Value) ?? 0.0;

            var classes = parseClasses(packageElement);

            packages.Add(new PackageCoverage(name, lineRate, branchRate, classes));
        }

        return packages;
    }

    private static List<ClassCoverage> parseClasses(XElement packageElement)
    {
        var classesElement = packageElement.Element("classes");
        if (classesElement == null)
        {
            return [];
        }

        var classes = new List<ClassCoverage>();

        foreach (var classElement in classesElement.Elements("class"))
        {
            var name = classElement.Attribute("name")?.Value ?? string.Empty;
            var filename = classElement.Attribute("filename")?.Value ?? string.Empty;
            var lineRate = parseDouble(classElement.Attribute("line-rate")?.Value) ?? 0.0;
            var branchRate = parseDouble(classElement.Attribute("branch-rate")?.Value) ?? 0.0;

            classes.Add(new ClassCoverage(name, filename, lineRate, branchRate));
        }

        return classes;
    }

    private static double? parseDouble(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var result) ? result : null;
    }

    private static int? parseInt(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var result) ? result : null;
    }
}
