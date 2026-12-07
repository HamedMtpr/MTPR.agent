using System.Globalization;
using System.Text;
using System.Text.Json;
using MTPR.Agent.Core.Models.Knowledge;

namespace MTPR.Agent.Core.Formatters;

/// <summary>
/// Renders declarations of the symbol index as text for the language model.
/// </summary>
internal static class SymbolFormatter
{
    /// <summary>
    /// Returns the name of a kind as the tools use it, such as <c>enum_member</c>.
    /// </summary>
    public static string NameOf(CodeSymbolKind kind) => JsonNamingPolicy.SnakeCaseLower.ConvertName(kind.ToString());

    /// <param name="symbols">The declarations to show.</param>
    /// <param name="total">The number of declarations that matched; a note is added when it exceeds the shown ones.</param>
    /// <param name="skippedFiles">The number of files that the index does not cover; a note is added when it is not zero.</param>
    public static string Format(IReadOnlyList<CodeSymbol> symbols, int total, int skippedFiles)
    {
        var builder = new StringBuilder();

        foreach (var symbol in symbols)
        {
            builder
                .AppendLine(CultureInfo.InvariantCulture, $"{symbol.Path}:{symbol.Line}: {NameOf(symbol.Kind)} {symbol.QualifiedName}")
                .AppendLine(CultureInfo.InvariantCulture, $"    {symbol.Signature}");

            if (symbol.Summary.Length > 0)
            {
                builder.AppendLine(CultureInfo.InvariantCulture, $"    // {symbol.Summary}");
            }
        }

        if (symbols.Count == 0)
        {
            builder.AppendLine("No symbols found.");
        }

        if (total > symbols.Count)
        {
            builder.AppendLine(CultureInfo.InvariantCulture, $"({total - symbols.Count} more symbols; narrow the query, the kind or the path.)");
        }

        if (skippedFiles > 0)
        {
            builder.AppendLine(CultureInfo.InvariantCulture, $"(The index does not cover {skippedFiles} C# files because of its limits.)");
        }

        return builder.ToString().TrimEnd();
    }
}
