namespace MTPR.Agent.Core.Models.Knowledge;

/// <summary>
/// The declarations and the imported namespaces of one C# file.
/// </summary>
/// <param name="Path">The file path relative to the workspace root, using '/' separators.</param>
/// <param name="Usings">The namespaces that the file imports, without aliases and static imports, in ordinal order.</param>
/// <param name="Symbols">The declared types and members in the order of their declaration.</param>
public sealed record SourceFileSymbols(
    string Path,
    IReadOnlyList<string> Usings,
    IReadOnlyList<CodeSymbol> Symbols);
