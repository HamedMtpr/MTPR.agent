using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Paths;

namespace MTPR.Agent.Core.Reviewers;

internal static partial class CurrentCoverageEvidence
{
    private static readonly System.Text.Json.JsonSerializerOptions jsonOptions = new()
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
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

        // Filter to production source files. The session, Git and the compiler write the path of one file in their own ways, so from here on
        // a file is named by its place.
        var places = new PathIdentity(root);
        var changedSources = allChangedPaths
            .Where(path => path.Length > 0 && File.Exists(Path.Combine(root, path)))
            .Select(path => places.OfPlace(Path.GetFullPath(path, root)))
            .Where(place => Path.GetExtension(place) is ".cs" or ".fs" or ".vb" && !RepositoryPath.IsTestPath(place))
            .ToHashSet(StringComparer.Ordinal);
        var physicalRoot = PhysicalPath.Resolve(Path.GetFullPath(root));
        var matched = new HashSet<string>(StringComparer.Ordinal);
        var coverable = new HashSet<string>(StringComparer.Ordinal);
        var executed = new HashSet<string>(StringComparer.Ordinal);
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

                // The compiler records the physical location of a source file. It differs from the workspace path when a
                // directory above the workspace is a link, so a path below the physical root is also tried below the workspace root.
                var changed = sources.Prepend(root)
                    .Select(source => Path.GetFullPath(filename, Path.GetFullPath(source, root)))
                    .SelectMany(candidate => new[] { candidate, Path.GetFullPath(RepositoryPath.ToRelative(physicalRoot, candidate), root) })
                    .Select(places.OfPlace)
                    .FirstOrDefault(changedSources.Contains);
                if (changed is null)
                {
                    continue;
                }

                var lines = element.Element("lines")
                    ?? throw new InvalidOperationException("Coverage for a changed file has no line data.");
                var hits = lines.Elements("line").Select(line => (string?)line.Attribute("hits")).ToList();
                matched.Add(changed);
                if (hits.Count > 0)
                {
                    coverable.Add(changed);
                }

                if (hits.Any(isExecuted))
                {
                    executed.Add(changed);
                }

                classes.Add(element.ToString(SaveOptions.DisableFormatting));
            }

            reports.Add(new { summary = coverage.Attributes().ToDictionary(attribute => attribute.Name.LocalName, attribute => attribute.Value), classes });
        }

        // A file that an earlier message of the same conversation changed and verified stays among the changes until the user commits it.
        // The tests of this run can be those of another project, so they need not execute it again as long as it has the content that was verified.
        var verifiedEarlier = session.VerifiedEarlier
            .Select(file => (Place: places.OfPlace(Path.GetFullPath(file.Key, root)), Content: file.Value))
            .Where(file => changedSources.Contains(file.Place) && !executed.Contains(file.Place))
            .Where(file => ContentIdentity.Of(Path.Combine(root, file.Place)) == file.Content)
            .Select(file => file.Place)
            .ToHashSet(StringComparer.Ordinal);

        // A C# file that declares no executable code cannot have an entry in a coverage report, so it needs none.
        var uncovered = changedSources.Except(verifiedEarlier).Except(matched).ToList();
        var declarations = uncovered
            .Where(place => Path.GetExtension(place) == ".cs" && !ExecutableCode.IsDeclaredIn(File.ReadAllText(Path.Combine(root, place))))
            .ToList();
        if (declarations.Count != uncovered.Count)
        {
            throw new InvalidOperationException("Coverage is missing for one or more changed production files.");
        }

        // A changed file is covered only when the current test run executed at least one of its coverable lines.
        var unexecuted = coverable.Except(executed).Except(verifiedEarlier).Order(StringComparer.Ordinal).ToList();
        if (unexecuted.Count > 0)
        {
            throw new InvalidOperationException(
                $"The tests did not execute any line of the changed production files: {string.Join(", ", unexecuted)}. Add tests that execute them.");
        }

        var result = JsonSerializer.Serialize(
            new
            {
                reports,
                changedFilesWithoutExecutableCode = declarations.Order(StringComparer.Ordinal),
                changedFilesVerifiedForEarlierMessages = verifiedEarlier.Count == 0 ? null : verifiedEarlier.Order(StringComparer.Ordinal)
            },
            jsonOptions);
        if (result.Length > 1024 * 1024)
        {
            throw new InvalidOperationException("Current-run coverage evidence exceeds the review input size limit.");
        }

        return result;
    }

    private static bool isExecuted(string? hits) =>
        long.TryParse(hits, NumberStyles.None, CultureInfo.InvariantCulture, out var count) && count > 0;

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
