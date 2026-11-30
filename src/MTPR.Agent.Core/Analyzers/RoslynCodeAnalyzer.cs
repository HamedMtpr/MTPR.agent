using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using MTPR.Agent.Core.Abstractions.Repositories;
using MTPR.Agent.Core.Models.Repositories;

namespace MTPR.Agent.Core.Analyzers;

/// <summary>
/// Uses the Roslyn syntax API to list the types declared in C# files.
/// </summary>
public sealed class RoslynCodeAnalyzer : ICodeAnalyzer
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<SourceFileSummary>> AnalyzeAsync(
        string root,
        IReadOnlyList<string> files,
        CancellationToken cancellationToken)
    {
        List<SourceFileSummary> summaries = [];

        foreach (var file in files)
        {
            var text = await File.ReadAllTextAsync(Path.Combine(root, file), cancellationToken);
            var tree = CSharpSyntaxTree.ParseText(text, cancellationToken: cancellationToken);
            var types = (await tree.GetRootAsync(cancellationToken)).
                DescendantNodes().
                OfType<BaseTypeDeclarationSyntax>().
                Select(toSummary).
                ToList();

            summaries.Add(new(file, types));
        }

        return summaries;
    }

    private static TypeSummary toSummary(BaseTypeDeclarationSyntax declaration)
    {
        var containingNamespace = declaration.
            Ancestors().
            OfType<BaseNamespaceDeclarationSyntax>().
            FirstOrDefault();

        return new(
            declaration.Identifier.Text,
            declaration.Kind().ToString().Replace("Declaration", string.Empty, StringComparison.Ordinal),
            containingNamespace?.Name.ToString() ?? string.Empty);
    }
}
