using System.Net;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using MTPR.Agent.Core.Builders;
using MTPR.Agent.Core.Models.Knowledge;

namespace MTPR.Agent.Core.Knowledge;

/// <summary>
/// Reads the declarations of a C# file from its syntax alone. Nothing is compiled, so a file with errors is read as far as it can be parsed.
/// </summary>
internal static partial class CSharpSymbolParser
{
    private const int maxSignatureCharacters = 300;

    // The first of these parts ends the signature of a declaration.
    private static readonly HashSet<SyntaxKind> bodyStarts =
    [
        SyntaxKind.Block,
        SyntaxKind.ArrowExpressionClause,
        SyntaxKind.AccessorList,
        SyntaxKind.EqualsValueClause,
        SyntaxKind.OpenBraceToken,
        SyntaxKind.SemicolonToken
    ];

    public static SourceFileSymbols Parse(string path, string text)
    {
        var root = CSharpSyntaxTree.ParseText(text).GetCompilationUnitRoot();
        List<CodeSymbol> symbols = [];

        foreach (var node in root.DescendantNodes())
        {
            // An incomplete declaration has no name and is left out.
            symbols.AddRange(declarationsOf(node)
                .Where(declaration => declaration.Identifier.ValueText.Length > 0)
                .Select(declaration => toSymbol(path, node, declaration.Kind, declaration.Identifier)));
        }

        var usings = root
            .DescendantNodes()
            .OfType<UsingDirectiveSyntax>()
            .Where(directive => directive.Alias is null && directive.StaticKeyword.IsKind(SyntaxKind.None))
            .Select(directive => directive.NamespaceOrType.ToString())
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToList();

        return new(path, usings, symbols);
    }

    private static IEnumerable<(CodeSymbolKind Kind, SyntaxToken Identifier)> declarationsOf(SyntaxNode node) =>
        node switch
        {
            BaseTypeDeclarationSyntax type => [(kindOf(type), type.Identifier)],
            DelegateDeclarationSyntax @delegate => [(CodeSymbolKind.Delegate, @delegate.Identifier)],
            MethodDeclarationSyntax method => [(CodeSymbolKind.Method, method.Identifier)],
            ConstructorDeclarationSyntax constructor => [(CodeSymbolKind.Constructor, constructor.Identifier)],
            PropertyDeclarationSyntax property => [(CodeSymbolKind.Property, property.Identifier)],
            EventDeclarationSyntax @event => [(CodeSymbolKind.Event, @event.Identifier)],
            EnumMemberDeclarationSyntax member => [(CodeSymbolKind.EnumMember, member.Identifier)],
            EventFieldDeclarationSyntax events => events.Declaration.Variables.Select(variable => (CodeSymbolKind.Event, variable.Identifier)),
            FieldDeclarationSyntax fields => fields.Declaration.Variables.Select(variable => (CodeSymbolKind.Field, variable.Identifier)),
            _ => []
        };

    private static CodeSymbolKind kindOf(BaseTypeDeclarationSyntax type) =>
        type.Kind() switch
        {
            SyntaxKind.ClassDeclaration => CodeSymbolKind.Class,
            SyntaxKind.StructDeclaration => CodeSymbolKind.Struct,
            SyntaxKind.InterfaceDeclaration => CodeSymbolKind.Interface,
            SyntaxKind.RecordDeclaration => CodeSymbolKind.Record,
            SyntaxKind.RecordStructDeclaration => CodeSymbolKind.RecordStruct,
            _ => CodeSymbolKind.Enum
        };

    private static CodeSymbol toSymbol(string path, SyntaxNode declaration, CodeSymbolKind kind, SyntaxToken identifier) =>
        new(
            identifier.ValueText,
            kind,
            string.Join('.', declaration.Ancestors().OfType<BaseTypeDeclarationSyntax>().Reverse().Select(type => type.Identifier.ValueText)),
            string.Join('.', declaration.Ancestors().OfType<BaseNamespaceDeclarationSyntax>().Reverse().Select(@namespace => @namespace.Name.ToString())),
            path,
            identifier.GetLocation().GetLineSpan().StartLinePosition.Line + 1,
            signatureOf(declaration, identifier),
            summaryOf(declaration));

    // The signature is the source text from the first modifier up to the body, the initializer or the end of the declaration.
    // A field declaration can declare several fields, so the signature of a field is the text up to its type, followed by its name.
    private static string signatureOf(SyntaxNode declaration, SyntaxToken identifier)
    {
        var parts = declaration.ChildNodesAndTokens().Where(part => !part.IsKind(SyntaxKind.AttributeList)).ToList();
        var end = parts
            .Where(part => bodyStarts.Contains(part.Kind()))
            .Select(part => part.SpanStart)
            .DefaultIfEmpty(declaration.Span.End)
            .First();
        var header = declaration is BaseFieldDeclarationSyntax field
            ? $"{textOf(declaration, parts[0].SpanStart, field.Declaration.Type.Span.End)} {identifier.ValueText}"
            : textOf(declaration, parts[0].SpanStart, end);

        return ContextText.Shorten(ContextText.SingleLine(header).Replace("( ", "(", StringComparison.Ordinal), maxSignatureCharacters);
    }

    private static string textOf(SyntaxNode declaration, int start, int end) =>
        declaration.SyntaxTree.GetText().ToString(TextSpan.FromBounds(start, end));

    private static string summaryOf(SyntaxNode declaration)
    {
        var summary = declaration
            .GetLeadingTrivia()
            .Select(trivia => trivia.GetStructure())
            .OfType<DocumentationCommentTriviaSyntax>()
            .SelectMany(comment => comment.Content.OfType<XmlElementSyntax>())
            .FirstOrDefault(element => element.StartTag.Name.LocalName.ValueText == "summary");

        if (summary is null)
        {
            return string.Empty;
        }

        var text = commentMarker().Replace(summary.Content.ToString(), string.Empty);
        var withNames = reference().Replace(text, "$1");

        return ContextText.SingleLine(WebUtility.HtmlDecode(tag().Replace(withNames, string.Empty)));
    }

    [GeneratedRegex(@"^[ \t]*///", RegexOptions.Multiline)]
    private static partial Regex commentMarker();

    // A reference such as <see cref="Name"/> is replaced by the name it refers to.
    [GeneratedRegex(@"<\w+\s+\w+\s*=\s*""([^""]*)""\s*/>")]
    private static partial Regex reference();

    [GeneratedRegex(@"</?\w[^>]*>")]
    private static partial Regex tag();
}
