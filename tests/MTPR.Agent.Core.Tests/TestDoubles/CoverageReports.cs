using System.Globalization;
using System.Security;

namespace MTPR.Agent.Core.Tests.TestDoubles;

/// <summary>
/// Builds Cobertura reports as a coverage collector writes them.
/// </summary>
public static class CoverageReports
{
    public static string Report(params string[] classes) => ReportWithSources([], classes);

    public static string ReportWithSources(string[] sources, params string[] classes)
    {
        var sourceElements = string.Concat(sources.Select(source => $"<source>{SecurityElement.Escape(source)}</source>"));

        return $"<coverage lines-valid=\"1\" lines-covered=\"1\" branches-valid=\"0\" branches-covered=\"0\">"
            + $"<sources>{sourceElements}</sources><packages><package name=\"App\"><classes>{string.Concat(classes)}</classes></package></packages></coverage>";
    }

    public static string Class(string file, params string[] lines) =>
        $"<class name=\"App.Type\" filename=\"{SecurityElement.Escape(file)}\"><methods /><lines>{string.Concat(lines)}</lines></class>";

    public static string Line(int number, int hits) =>
        string.Create(CultureInfo.InvariantCulture, $"<line number=\"{number}\" hits=\"{hits}\" branch=\"False\" />");

    public static string Condition(int number, int hits, string coverage) =>
        string.Create(CultureInfo.InvariantCulture, $"<line number=\"{number}\" hits=\"{hits}\" branch=\"True\" condition-coverage=\"{coverage}\" />");

    public static string[] Lines(int hits, params int[] numbers) => [.. numbers.Select(number => Line(number, hits))];
}
