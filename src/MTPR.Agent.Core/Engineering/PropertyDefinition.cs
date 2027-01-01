namespace MTPR.Agent.Core.Engineering;

/// <summary>
/// One place where a file of the workspace sets an MSBuild property.
/// </summary>
/// <param name="File">The file path relative to the workspace root, using '/' separators.</param>
/// <param name="Name">The name of the property.</param>
/// <param name="Value">The value as it is written; empty when the place clears the property.</param>
/// <param name="Position">Where the element of the property starts in the text of the file.</param>
internal sealed record PropertyDefinition(string File, string Name, string Value, int Position);
