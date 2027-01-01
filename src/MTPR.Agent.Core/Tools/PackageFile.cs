using MTPR.Agent.Core.Engineering;

namespace MTPR.Agent.Core.Tools;

/// <summary>
/// An MSBuild file of the workspace, which can reference packages and set the properties that hold their versions.
/// </summary>
/// <param name="Path">The file path relative to the workspace root, using '/' separators.</param>
/// <param name="Content">The text of the file.</param>
/// <param name="Declarations">The places of the file that reference a package, in the order of the file.</param>
internal sealed record PackageFile(string Path, Utf8TextFile Content, IReadOnlyList<PackageDeclaration> Declarations);
