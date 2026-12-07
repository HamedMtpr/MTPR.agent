namespace MTPR.Agent.Core.Models.Knowledge;

/// <summary>
/// One section of a documentation file: the text below a heading, up to the next heading.
/// </summary>
/// <param name="Path">
/// The file path relative to the workspace root, using '/' separators. A file from a knowledge directory outside the workspace has its absolute path.
/// </param>
/// <param name="Title">The headings that lead to the section, from the outermost to the innermost, separated by ' > '.</param>
/// <param name="Line">The line of the heading, starting at 1.</param>
/// <param name="Content">The text of the section without its heading.</param>
public sealed record DocumentSection(string Path, string Title, int Line, string Content);
