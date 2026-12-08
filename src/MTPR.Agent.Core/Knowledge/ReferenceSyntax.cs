using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using MTPR.Agent.Core.Models.Knowledge;

namespace MTPR.Agent.Core.Knowledge;

/// <summary>
/// Finds the identifiers with a given name in a C# file and tells from the syntax how each one is used.
/// Nothing is compiled, so the name is compared and not resolved. Comments and strings contain no identifiers,
/// except the references of documentation comments, which are found as well.
/// </summary>
internal static class ReferenceSyntax
{
    public static IReadOnlyList<SymbolReference> Find(string path, string text, string name)
    {
        var tree = CSharpSyntaxTree.ParseText(text);
        var lines = tree.GetText().Lines;

        return
        [
            .. tree
                .GetRoot()
                .DescendantTokens(descendIntoTrivia: true)
                .Where(token => token.IsKind(SyntaxKind.IdentifierToken) && token.ValueText == name)
                .Select(token => (Token: token, Line: token.GetLocation().GetLineSpan().StartLinePosition.Line))
                .Select(place => new SymbolReference(
                    path,
                    place.Line + 1,
                    roleOf(place.Token),
                    containerOf(place.Token),
                    lines[place.Line].ToString().Trim()))
        ];
    }

    private static SymbolReferenceRole roleOf(SyntaxToken token)
    {
        // An identifier outside of a name expression names what its node declares: a type, a member, a parameter or a variable.
        if (token.Parent is not SimpleNameSyntax name)
        {
            return SymbolReferenceRole.Declaration;
        }

        // In 'a.b.Name' and in 'Namespace.Name' the qualified expression stands where the name is used.
        ExpressionSyntax expression = name;

        while (isRightSideOf(expression.Parent!, expression))
        {
            expression = (ExpressionSyntax)expression.Parent!;
        }

        return expression.Parent switch
        {
            InvocationExpressionSyntax => SymbolReferenceRole.Call,
            ObjectCreationExpressionSyntax => SymbolReferenceRole.Creation,
            _ => SyntaxFacts.IsInTypeOnlyContext(name) ? SymbolReferenceRole.Type : SymbolReferenceRole.Use
        };
    }

    private static bool isRightSideOf(SyntaxNode parent, ExpressionSyntax expression) =>
        parent switch
        {
            MemberAccessExpressionSyntax access => access.Name == expression,
            QualifiedNameSyntax qualified => qualified.Right == expression,
            MemberBindingExpressionSyntax => true,
            _ => false
        };

    // The container is the member around the place. A declaration is contained in what encloses it, not in itself.
    private static string containerOf(SyntaxToken token)
    {
        var ancestors = token.Parent!.Ancestors().ToList();
        var member = ancestors.OfType<MemberDeclarationSyntax>().FirstOrDefault() switch
        {
            MethodDeclarationSyntax method => method.Identifier.ValueText,
            ConstructorDeclarationSyntax constructor => constructor.Identifier.ValueText,
            PropertyDeclarationSyntax property => property.Identifier.ValueText,
            _ => string.Empty
        };
        var types = ancestors.OfType<BaseTypeDeclarationSyntax>().Reverse().Select(type => type.Identifier.ValueText);
        var namespaces = ancestors.OfType<BaseNamespaceDeclarationSyntax>().Reverse().Select(declaration => declaration.Name.ToString());

        return string.Join('.', namespaces.Concat(types).Append(member).Where(part => part.Length > 0));
    }
}
