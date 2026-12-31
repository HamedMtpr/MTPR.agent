using System.Globalization;
using System.Xml.Linq;
using MTPR.Agent.Core.Paths;

namespace MTPR.Agent.Core.Engineering;

/// <summary>
/// Reads from the coverage reports of a test run which code of the workspace the tests did not execute.
/// A file that several reports describe is covered where any of them covers it.
/// </summary>
internal static class CoverageGapFinder
{
    /// <param name="reports">The Cobertura reports of one test run.</param>
    /// <param name="workspaceRoot">The absolute workspace root.</param>
    /// <returns>The files of the workspace with code that was not executed, the least tested files first.</returns>
    /// <exception cref="System.Xml.XmlException">A report is not XML.</exception>
    public static IReadOnlyList<CoverageGap> Find(IReadOnlyList<string> reports, string workspaceRoot)
    {
        var root = Path.GetFullPath(workspaceRoot);
        var physicalRoot = PhysicalPath.Resolve(root);
        PathIdentity places = new(root);
        Dictionary<string, SortedDictionary<int, LineState>> files = new(StringComparer.Ordinal);

        foreach (var report in reports)
        {
            var coverage = XDocument.Parse(report).Root!;
            string[] sources = [.. coverage.Element("sources")?.Elements("source").Select(source => source.Value) ?? []];

            foreach (var element in coverage.Descendants("class"))
            {
                var path = locate(places, root, physicalRoot, sources, (string?)element.Attribute("filename"));

                if (path is not null)
                {
                    merge(getLines(files, path), element);
                }
            }
        }

        return
        [
            .. files
                .Select(file => toGap(file.Key, file.Value))
                .Where(gap => gap.UncoveredLines > 0 || gap.PartlyCoveredLines.Count > 0)
                .OrderByDescending(gap => gap.UncoveredLines)
                .ThenBy(gap => gap.Path, StringComparer.Ordinal)
        ];
    }

    // A report names a file relative to one of its source directories, or with its full path. The compiler records the
    // physical location, so a path below the physical root is also tried below the workspace root. Two reports can write
    // the path of one file in two ways, so the file is named by its place.
    private static string? locate(PathIdentity places, string root, string physicalRoot, string[] sources, string? filename)
    {
        if (string.IsNullOrWhiteSpace(filename))
        {
            return null;
        }

        return sources
            .Prepend(root)
            .Select(source => Path.GetFullPath(filename, Path.GetFullPath(source, root)))
            .SelectMany(candidate => new[] { candidate, Path.GetFullPath(RepositoryPath.ToRelative(physicalRoot, candidate), root) })
            .Where(candidate => RepositoryPath.IsInside(root, candidate) && File.Exists(candidate))
            .Select(places.OfPlace)
            .FirstOrDefault();
    }

    private static SortedDictionary<int, LineState> getLines(Dictionary<string, SortedDictionary<int, LineState>> files, string path)
    {
        if (!files.TryGetValue(path, out var lines))
        {
            lines = [];
            files[path] = lines;
        }

        return lines;
    }

    private static void merge(SortedDictionary<int, LineState> lines, XElement element)
    {
        foreach (var line in element.Element("lines")?.Elements("line") ?? [])
        {
            if (!int.TryParse((string?)line.Attribute("number"), NumberStyles.None, CultureInfo.InvariantCulture, out var number))
            {
                continue;
            }

            var executed = long.TryParse((string?)line.Attribute("hits"), NumberStyles.None, CultureInfo.InvariantCulture, out var hits) && hits > 0;
            var conditions = (string?)line.Attribute("condition-coverage") ?? string.Empty;
            var known = lines.GetValueOrDefault(number);

            lines[number] = new(
                known.Executed || executed,
                known.HasConditions || conditions.Length > 0,
                known.TookEveryCondition || conditions.StartsWith("100%", StringComparison.Ordinal));
        }
    }

    private static CoverageGap toGap(string path, SortedDictionary<int, LineState> lines)
    {
        List<string> ranges = [];
        int? first = null;
        var last = 0;

        // Lines that cannot be executed lie between the lines of a report, so a range ends only at an executed line.
        foreach (var (number, state) in lines)
        {
            if (!state.Executed)
            {
                first ??= number;
                last = number;
            }
            else if (first is not null)
            {
                ranges.Add(format(first.Value, last));
                first = null;
            }
        }

        if (first is not null)
        {
            ranges.Add(format(first.Value, last));
        }

        return new(
            path,
            lines.Count,
            lines.Values.Count(state => !state.Executed),
            ranges,
            [.. lines.Where(line => line.Value is { Executed: true, HasConditions: true, TookEveryCondition: false }).Select(line => line.Key)]);
    }

    private static string format(int first, int last) =>
        first == last
            ? first.ToString(CultureInfo.InvariantCulture)
            : string.Create(CultureInfo.InvariantCulture, $"{first}-{last}");

    private readonly record struct LineState(bool Executed, bool HasConditions, bool TookEveryCondition);
}
