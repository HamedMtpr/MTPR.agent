using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace MTPR.Agent.Core.Reviewers;

/// <summary>
/// Decides from syntax alone whether a C# file declares code that a coverage collector can report.
/// </summary>
/// <remarks>
/// A file is free of executable code only when every construct in it is known to compile to no coverable line:
/// enums, delegates, members without a body, constants, fields without an initializer and field-like events.
/// Anything else, including syntax that cannot be classified, counts as executable code.
/// </remarks>
internal static class ExecutableCode
{
    /// <summary>
    /// Determines whether the source may declare executable code.
    /// </summary>
    /// <param name="source">The text of a C# file.</param>
    /// <returns><see langword="false"/> only when the source provably declares no executable code.</returns>
    public static bool IsDeclaredIn(string source)
    {
        var root = CSharpSyntaxTree.ParseText(source).GetCompilationUnitRoot();

        // Invalid syntax cannot be classified, and conditional compilation may enable code that this parse does not see.
        return root.ContainsDiagnostics
            || root.DescendantNodes(descendIntoTrivia: true).OfType<IfDirectiveTriviaSyntax>().Any()
            || root.Members.Any(isExecutable);
    }

    private static bool isExecutable(MemberDeclarationSyntax member) => member switch
    {
        BaseNamespaceDeclarationSyntax @namespace => @namespace.Members.Any(isExecutable),
        EnumDeclarationSyntax or DelegateDeclarationSyntax => false,
        TypeDeclarationSyntax type => type.ParameterList is not null || type.Members.Any(nested => isExecutable(nested, type)),
        _ => true
    };

    private static bool isExecutable(MemberDeclarationSyntax member, TypeDeclarationSyntax type) => member switch
    {
        FieldDeclarationSyntax field => !field.Modifiers.Any(SyntaxKind.ConstKeyword)
            && field.Declaration.Variables.Any(variable => variable.Initializer is not null),
        EventFieldDeclarationSyntax => false,
        BaseMethodDeclarationSyntax method => method.Body is not null || method.ExpressionBody is not null,
        BasePropertyDeclarationSyntax property => hasAccessorCode(property, type),
        _ => isExecutable(member)
    };

    // Accessors without a body compile to code only for an auto-implemented property.
    private static bool hasAccessorCode(BasePropertyDeclarationSyntax property, TypeDeclarationSyntax type) =>
        property.AccessorList is not { } accessors
        || property is PropertyDeclarationSyntax { Initializer: not null }
        || accessors.Accessors.Any(accessor => accessor.Body is not null || accessor.ExpressionBody is not null)
        || !(property.Modifiers.Any(SyntaxKind.AbstractKeyword)
            || property.Modifiers.Any(SyntaxKind.ExternKeyword)
            || property.Modifiers.Any(SyntaxKind.PartialKeyword)
            || (type is InterfaceDeclarationSyntax && !property.Modifiers.Any(SyntaxKind.StaticKeyword)));
}
