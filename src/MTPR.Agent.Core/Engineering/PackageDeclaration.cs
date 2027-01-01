namespace MTPR.Agent.Core.Engineering;

/// <summary>
/// One place where a file of the workspace references a package or defines its version.
/// </summary>
/// <param name="File">The file path relative to the workspace root, using '/' separators.</param>
/// <param name="Element">The name of the MSBuild item, such as <c>PackageReference</c> or <c>PackageVersion</c>, or of the property that holds the version.</param>
/// <param name="Name">The package identifier.</param>
/// <param name="Version">The version as it is written; empty when the place has none because another file defines it.</param>
/// <param name="VersionPosition">Where the attribute or the element with the version starts in the text of the file.</param>
internal sealed record PackageDeclaration(string File, string Element, string Name, string Version, int VersionPosition)
{
    /// <summary>
    /// Gets a value indicating whether the place defines a version.
    /// </summary>
    public bool HasVersion => Version.Length > 0;

    /// <summary>
    /// Gets a value indicating whether the version is the value of an MSBuild property, which is defined elsewhere.
    /// </summary>
    public bool UsesProperty => Version.Contains("$(", StringComparison.Ordinal);
}
