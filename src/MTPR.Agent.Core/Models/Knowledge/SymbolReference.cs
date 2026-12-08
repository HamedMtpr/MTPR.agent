namespace MTPR.Agent.Core.Models.Knowledge;

/// <summary>
/// One place where a name occurs in the code of the workspace.
/// </summary>
/// <param name="Path">The file path relative to the workspace root, using '/' separators.</param>
/// <param name="Line">The line of the place, starting at 1.</param>
/// <param name="Role">How the name is used there.</param>
/// <param name="Container">The full name of the member or the type that contains the place; empty outside of a type.</param>
/// <param name="Text">The source line of the place without its indentation.</param>
public sealed record SymbolReference(string Path, int Line, SymbolReferenceRole Role, string Container, string Text);
