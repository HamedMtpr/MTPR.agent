namespace MTPR.Agent.Core.Models.Knowledge;

/// <summary>
/// A type or a member that is declared in a source file of the workspace.
/// </summary>
/// <param name="Name">The declared name.</param>
/// <param name="Kind">The kind of the declaration.</param>
/// <param name="ContainingType">The enclosing types from the outermost to the innermost, separated by dots; empty for a top-level type.</param>
/// <param name="Namespace">The containing namespace; empty for the global namespace.</param>
/// <param name="Path">The file path relative to the workspace root, using '/' separators.</param>
/// <param name="Line">The line of the declaration, starting at 1.</param>
/// <param name="Signature">The declaration without its body, on a single line.</param>
/// <param name="Summary">The summary of the documentation comment on a single line; empty when there is none.</param>
public sealed record CodeSymbol(
    string Name,
    CodeSymbolKind Kind,
    string ContainingType,
    string Namespace,
    string Path,
    int Line,
    string Signature,
    string Summary)
{
    /// <summary>
    /// Gets the name together with its namespace and its enclosing types.
    /// </summary>
    public string QualifiedName =>
        string.Join('.', new[] { Namespace, ContainingType, Name }.Where(part => part.Length > 0));
}
