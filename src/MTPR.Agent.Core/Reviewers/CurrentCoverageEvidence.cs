using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using MTPR.Agent.Core.Models.Coding;

namespace MTPR.Agent.Core.Reviewers;

internal static partial class CurrentCoverageEvidence
{
    private static readonly System.Text.Json.JsonSerializerOptions jsonOptions = new()
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    [GeneratedRegex(@"^diff --git (?:""a/((?:[^""\\]|\\.)+)""|a/(.+?)) (?:""b/((?:[^""\\]|\\.)+)""|b/(.+))$", RegexOptions.Multiline)]
    private static partial Regex DiffHeaderRegex();

    public static string Format(CodingSession session, ReviewChangeInput changes, string root)
    {
        var evidence = session.TestCoverage ?? throw new InvalidOperationException("Coverage from the current test run is unavailable.");
        if (session.Tests != VerificationState.Passed || evidence.Changes.StagedDiff != changes.StagedDiff
            || evidence.Changes.WorkingTreeDiff != changes.WorkingTreeDiff || evidence.Changes.CommittedDiff != changes.CommittedDiff
            || !evidence.Changes.UntrackedFiles.SequenceEqual(changes.UntrackedFiles) || evidence.Reports.Count == 0)
        {
            throw new InvalidOperationException("Coverage does not correspond to the current changes and test run.");
        }

        // Start with recorded changed paths from session
        var allChangedPaths = new HashSet<string>(session.ChangedPaths, StringComparer.Ordinal);
        
        // Extract and merge changed files from all diffs (staged, working tree, and committed)
        extractChangedFiles(changes.StagedDiff, allChangedPaths);
        extractChangedFiles(changes.WorkingTreeDiff, allChangedPaths);
        extractChangedFiles(changes.CommittedDiff, allChangedPaths);

        // Add untracked files
        foreach (var file in changes.UntrackedFiles)
        {
            allChangedPaths.Add(file.Path);
        }

        // Filter to production source files
        var changedSources = allChangedPaths
            .Where(path => path.Length > 0 && Path.GetExtension(path) is ".cs" or ".fs" or ".vb")
            .Where(path => !isTestPath(path))
            .Select(path => Path.GetFullPath(path, root))
            .Where(File.Exists)
            .ToList();
        var matched = new List<string>();
        var reports = new List<object>();
        foreach (var xml in evidence.Reports)
        {
            var document = XDocument.Parse(xml);
            var coverage = document.Root!;
            if (coverage.Name != "coverage" || coverage.Element("packages") is null
                || !validCounts(coverage, "lines") || !validCounts(coverage, "branches"))
            {
                throw new InvalidOperationException("A current-run coverage report is invalid.");
            }

            var sources = coverage.Element("sources")?.Elements("source").Select(element => element.Value).ToArray() ?? [];
            var classes = new List<string>();
            foreach (var element in coverage.Descendants("class"))
            {
                var filename = (string?)element.Attribute("filename");
                if (string.IsNullOrWhiteSpace(filename))
                {
                    continue;
                }

                var candidates = sources.Prepend(root).Select(source => Path.GetFullPath(filename, Path.GetFullPath(source, root)));
                foreach (var candidate in candidates)
                {
                    if (changedSources.Any(path => Path.GetRelativePath(path, candidate) == "."))
                    {
                        if (element.Element("lines") is null)
                        {
                            throw new InvalidOperationException("Coverage for a changed file has no line data.");
                        }

                        matched.Add(candidate);
                        classes.Add(element.ToString(SaveOptions.DisableFormatting));
                        break;
                    }
                }
            }

            reports.Add(new { summary = coverage.Attributes().ToDictionary(attribute => attribute.Name.LocalName, attribute => attribute.Value), classes });
        }

        if (changedSources.Any(path => matched.All(candidate => Path.GetRelativePath(path, candidate) != ".")))
        {
            throw new InvalidOperationException("Coverage is missing for one or more changed production files.");
        }

        var result = JsonSerializer.Serialize(reports, jsonOptions);
        if (result.Length > 1024 * 1024)
        {
            throw new InvalidOperationException("Current-run coverage evidence exceeds the review input size limit.");
        }

        return result;
    }

    private static bool isTestPath(string path) =>
        Path.GetDirectoryName(path)!.Split('/', '\\').Any(segment =>
            segment.Equals("test", StringComparison.OrdinalIgnoreCase)
            || segment.Equals("tests", StringComparison.OrdinalIgnoreCase)
            || segment.EndsWith(".Tests", StringComparison.OrdinalIgnoreCase));

    private static bool validCounts(XElement coverage, string prefix) =>
        int.TryParse((string?)coverage.Attribute($"{prefix}-valid"), out var valid) && valid >= 0
        && int.TryParse((string?)coverage.Attribute($"{prefix}-covered"), out var covered) && covered >= 0 && covered <= valid;

    private static void extractChangedFiles(string diff, HashSet<string> files)
    {
        if (string.IsNullOrWhiteSpace(diff))
        {
            return;
        }

        foreach (Match match in DiffHeaderRegex().Matches(diff))
        {
            if (match.Success && match.Groups.Count > 4)
            {
                // Use the 'b/' path (new path) which handles renames correctly
                // Groups: 1=quoted a/, 2=unquoted a/, 3=quoted b/, 4=unquoted b/
                var path = match.Groups[3].Success ? unquoteGitPath(match.Groups[3].Value) : match.Groups[4].Value;
                if (!string.IsNullOrWhiteSpace(path))
                {
                    files.Add(path);
                }
            }
        }
    }

    private static string unquoteGitPath(string quotedPath)
    {
        var bytes = new List<byte>();
        for (var i = 0; i < quotedPath.Length; i++)
        {
            if (quotedPath[i] == '\\' && i + 1 < quotedPath.Length)
            {
                var nextChar = quotedPath[i + 1];
                
                // Check for octal escape \nnn
                if (i + 3 < quotedPath.Length && char.IsDigit(nextChar) 
                    && char.IsDigit(quotedPath[i + 2]) && char.IsDigit(quotedPath[i + 3]))
                {
                    var octal = quotedPath.Substring(i + 1, 3);
                    var value = Convert.ToByte(octal, 8);
                    bytes.Add(value);
                    i += 3;
                    continue;
                }
                
                // Handle common escape sequences
                switch (nextChar)
                {
                    case 't':
                        bytes.Add((byte)'\t');
                        i++;
                        continue;
                    case 'n':
                        bytes.Add((byte)'\n');
                        i++;
                        continue;
                    case 'r':
                        bytes.Add((byte)'\r');
                        i++;
                        continue;
                    case '"':
                        bytes.Add((byte)'"');
                        i++;
                        continue;
                    case '\\':
                        bytes.Add((byte)'\\');
                        i++;
                        continue;
                }
            }

            // For unescaped characters, handle surrogate pairs correctly
            if (char.IsHighSurrogate(quotedPath[i]) && i + 1 < quotedPath.Length && char.IsLowSurrogate(quotedPath[i + 1]))
            {
                // Encode the surrogate pair as a single UTF-8 sequence
                var charBytes = System.Text.Encoding.UTF8.GetBytes(new[] { quotedPath[i], quotedPath[i + 1] });
                bytes.AddRange(charBytes);
                i++; // Skip the low surrogate
            }
            else
            {
                // Single character encoding
                var charBytes = System.Text.Encoding.UTF8.GetBytes(new[] { quotedPath[i] });
                bytes.AddRange(charBytes);
            }
        }

        return System.Text.Encoding.UTF8.GetString(bytes.ToArray());
    }
}
