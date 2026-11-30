using System.Text.RegularExpressions;
using System.Xml.Linq;
using MTPR.Agent.Core.Abstractions.Repositories;
using MTPR.Agent.Core.Models.Repositories;
using MTPR.Agent.Core.Paths;

namespace MTPR.Agent.Core.Parsers;

/// <summary>
/// Reads classic <c>.sln</c> and XML <c>.slnx</c> solution files.
/// </summary>
public sealed class SolutionParser : ISolutionParser
{
    private static readonly Regex projectLine = new(
        @"^Project\(""\{[^}]+\}""\)\s*=\s*""[^""]*"",\s*""(?<path>[^""]+)""",
        RegexOptions.Multiline | RegexOptions.CultureInvariant);

    /// <inheritdoc />
    public async Task<SolutionInfo> ParseAsync(string root, string relativePath, CancellationToken cancellationToken)
    {
        var fullPath = Path.Combine(root, relativePath);
        var content = await File.ReadAllTextAsync(fullPath, cancellationToken);
        var directory = Path.GetDirectoryName(fullPath)!;
        var references = Path.GetExtension(fullPath).Equals(".slnx", StringComparison.OrdinalIgnoreCase)
            ? readSlnx(content)
            : readSln(content);

        var projects = references.
            Where(RepositoryPath.IsProject).
            Select(reference => RepositoryPath.Resolve(root, directory, reference)).
            Order(StringComparer.Ordinal).
            ToList();

        return new(relativePath, projects);
    }

    private static IEnumerable<string> readSlnx(string content) =>
        XDocument.
            Parse(content).
            Descendants("Project").
            Select(project => (string)project.Attribute("Path")!);

    private static IEnumerable<string> readSln(string content) =>
        projectLine.Matches(content).Select(match => match.Groups["path"].Value);
}
