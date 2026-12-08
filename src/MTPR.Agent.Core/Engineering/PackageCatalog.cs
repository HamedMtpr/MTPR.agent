using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using MTPR.Agent.Core.Paths;

namespace MTPR.Agent.Core.Engineering;

/// <summary>
/// Reads from the text of an MSBuild file which packages it references and where their versions are written,
/// and changes a version in place, so that the rest of the file keeps its form.
/// </summary>
internal static partial class PackageCatalog
{
    private const string versionAttribute = "Version";
    private const string versionOverrideAttribute = "VersionOverride";

    private static readonly string[] packageElements = ["PackageReference", "PackageVersion", "GlobalPackageReference"];

    private static readonly string[] importedFileExtensions = [".props", ".targets"];

    /// <summary>
    /// Determines whether a file can reference packages: a project file or an MSBuild file that projects import.
    /// </summary>
    public static bool IsPackageFile(string path) =>
        RepositoryPath.IsProject(path) || importedFileExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    /// <param name="file">The file path relative to the workspace root.</param>
    /// <param name="text">The text of the file.</param>
    /// <returns>The places of the file that reference a package, in the order of the file.</returns>
    /// <exception cref="XmlException">The text is not XML.</exception>
    public static IReadOnlyList<PackageDeclaration> Read(string file, string text)
    {
        var lineStarts = findLineStarts(text);

        return
        [
            .. XDocument
                .Parse(text, LoadOptions.SetLineInfo)
                .Descendants()
                .Where(element => packageElements.Contains(element.Name.LocalName))
                .Select(element => toDeclaration(file, element, lineStarts))
                .OfType<PackageDeclaration>()
        ];
    }

    /// <returns>
    /// The text with the new version at the place, or <see langword="null"/> when the version is written in a form that cannot be changed in place.
    /// </returns>
    public static string? SetVersion(string text, PackageDeclaration declaration, string version)
    {
        var match = versionPattern().Match(text, declaration.VersionPosition);

        if (!match.Success)
        {
            return null;
        }

        var written = match.Groups["version"];

        return string.Concat(text.AsSpan(0, written.Index), version, text.AsSpan(written.Index + written.Length));
    }

    private static PackageDeclaration? toDeclaration(string file, XElement element, List<int> lineStarts)
    {
        var name = ((string?)element.Attribute("Include") ?? (string?)element.Attribute("Update"))?.Trim();

        if (string.IsNullOrEmpty(name))
        {
            return null;
        }

        // The version is an attribute, or a child element in the form that older projects use.
        XObject? version = element.Attribute(versionAttribute)
            ?? element.Attribute(versionOverrideAttribute)
            ?? (XObject?)element.Elements().FirstOrDefault(child => child.Name.LocalName == versionAttribute);

        return version switch
        {
            XAttribute attribute => new(file, element.Name.LocalName, name, attribute.Value.Trim(), positionOf(attribute, lineStarts)),
            XElement child => new(file, element.Name.LocalName, name, child.Value.Trim(), positionOf(child, lineStarts)),
            _ => new(file, element.Name.LocalName, name, string.Empty, 0)
        };
    }

    // The reader reports the line and the column of the name of an attribute or an element.
    private static int positionOf(IXmlLineInfo place, List<int> lineStarts) => lineStarts[place.LineNumber - 1] + place.LinePosition - 1;

    // The reader starts a new line after a line feed, after a carriage return and after both together.
    private static List<int> findLineStarts(string text)
    {
        List<int> starts = [0];

        for (var index = 0; index < text.Length; index++)
        {
            if (text[index] == '\n' || (text[index] == '\r' && (index + 1 == text.Length || text[index + 1] != '\n')))
            {
                starts.Add(index + 1);
            }
        }

        return starts;
    }

    [GeneratedRegex("""\G(?:Version(?:Override)?\s*=\s*(?:"(?<version>[^"]*)"|'(?<version>[^']*)')|Version\s*>(?<version>[^<]*)</)""", RegexOptions.CultureInvariant)]
    private static partial Regex versionPattern();
}
