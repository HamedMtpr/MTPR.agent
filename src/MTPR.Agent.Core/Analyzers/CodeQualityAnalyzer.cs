using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using MTPR.Agent.Core.Abstractions.Repositories;
using MTPR.Agent.Core.Models.Repositories;

namespace MTPR.Agent.Core.Analyzers;

/// <summary>
/// Analyzes C# source code using Roslyn to detect code quality issues.
/// </summary>
public sealed class CodeQualityAnalyzer : ICodeQualityAnalyzer
{
    private const int maxMethodLength = 100;
    private const int maxParameterCount = 5;
    private const int maxComplexity = 10;

    /// <inheritdoc />
    public async Task<IReadOnlyList<CodeQualityIssue>> AnalyzeAsync(
        string root,
        IReadOnlyList<string> files,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        ArgumentNullException.ThrowIfNull(files);

        var issues = new List<CodeQualityIssue>();

        foreach (var relativePath in files)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var fullPath = Path.Combine(root, relativePath);

            if (!File.Exists(fullPath))
            {
                continue;
            }

            try
            {
                var source = await File.ReadAllTextAsync(fullPath, cancellationToken);
                var tree = CSharpSyntaxTree.ParseText(source, cancellationToken: cancellationToken);
                var rootNode = await tree.GetRootAsync(cancellationToken);

                analyzeTree(relativePath, rootNode, issues);
            }
            catch (Exception) when (!cancellationToken.IsCancellationRequested)
            {
                // Skip files that cannot be parsed
            }
        }

        return issues;
    }

    private static void analyzeTree(string filePath, SyntaxNode root, List<CodeQualityIssue> issues)
    {
        // Check for long methods
        foreach (var method in root.DescendantNodes().OfType<MethodDeclarationSyntax>())
        {
            var lineSpan = method.GetLocation().GetLineSpan();
            var lineCount = lineSpan.EndLinePosition.Line - lineSpan.StartLinePosition.Line + 1;

            if (lineCount > maxMethodLength)
            {
                issues.Add(
                    new CodeQualityIssue(
                        filePath,
                        lineSpan.StartLinePosition.Line + 1,
                        CodeQualitySeverity.Warning,
                        "LongMethod",
                        $"Method '{method.Identifier.Text}' is {lineCount} lines long. Consider refactoring methods over {maxMethodLength} lines."));
            }

            // Check parameter count
            if (method.ParameterList.Parameters.Count > maxParameterCount)
            {
                issues.Add(
                    new CodeQualityIssue(
                        filePath,
                        lineSpan.StartLinePosition.Line + 1,
                        CodeQualitySeverity.Warning,
                        "TooManyParameters",
                        $"Method '{method.Identifier.Text}' has {method.ParameterList.Parameters.Count} parameters. Consider reducing to {maxParameterCount} or fewer."));
            }

            // Check cyclomatic complexity
            var complexity = calculateComplexity(method);
            if (complexity > maxComplexity)
            {
                issues.Add(
                    new CodeQualityIssue(
                        filePath,
                        lineSpan.StartLinePosition.Line + 1,
                        CodeQualitySeverity.Warning,
                        "HighComplexity",
                        $"Method '{method.Identifier.Text}' has cyclomatic complexity of {complexity}. Consider refactoring methods over {maxComplexity}."));
            }
        }

        // Check for large classes
        foreach (var classDecl in root.DescendantNodes().OfType<ClassDeclarationSyntax>())
        {
            var lineSpan = classDecl.GetLocation().GetLineSpan();
            var lineCount = lineSpan.EndLinePosition.Line - lineSpan.StartLinePosition.Line + 1;

            if (lineCount > 300)
            {
                issues.Add(
                    new CodeQualityIssue(
                        filePath,
                        lineSpan.StartLinePosition.Line + 1,
                        CodeQualitySeverity.Info,
                        "LargeClass",
                        $"Class '{classDecl.Identifier.Text}' is {lineCount} lines long. Consider splitting large classes."));
            }

            // Check for god objects (too many methods)
            var methodCount = classDecl.Members.OfType<MethodDeclarationSyntax>().Count();
            if (methodCount > 20)
            {
                issues.Add(
                    new CodeQualityIssue(
                        filePath,
                        lineSpan.StartLinePosition.Line + 1,
                        CodeQualitySeverity.Warning,
                        "TooManyMethods",
                        $"Class '{classDecl.Identifier.Text}' has {methodCount} methods. Consider splitting classes with more than 20 methods."));
            }
        }

        // Check for empty catch blocks
        foreach (var catchClause in root.DescendantNodes().OfType<CatchClauseSyntax>())
        {
            if (catchClause.Block.Statements.Count == 0)
            {
                var lineSpan = catchClause.GetLocation().GetLineSpan();
                issues.Add(
                    new CodeQualityIssue(
                        filePath,
                        lineSpan.StartLinePosition.Line + 1,
                        CodeQualitySeverity.Error,
                        "EmptyCatch",
                        "Empty catch block suppresses exceptions. Add proper error handling or logging."));
            }
        }

        // Check for magic numbers
        foreach (var literal in root.DescendantNodes().OfType<LiteralExpressionSyntax>())
        {
            if (literal.IsKind(SyntaxKind.NumericLiteralExpression))
            {
                var value = literal.Token.ValueText;
                if (value != "0" && value != "1" && value != "-1")
                {
                    var parent = literal.Parent;
                    var isConstant = false;
                    var isEnum = false;

                    if (parent is not null)
                    {
                        isConstant = parent.AncestorsAndSelf()
                            .OfType<VariableDeclarationSyntax>()
                            .Any(v => v.Parent is FieldDeclarationSyntax field && field.Modifiers.Any(m => m.IsKind(SyntaxKind.ConstKeyword)));

                        isEnum = parent.AncestorsAndSelf().OfType<EnumMemberDeclarationSyntax>().Any();
                    }

                    if (!isConstant && !isEnum)
                    {
                        var lineSpan = literal.GetLocation().GetLineSpan();
                        issues.Add(
                            new CodeQualityIssue(
                                filePath,
                                lineSpan.StartLinePosition.Line + 1,
                                CodeQualitySeverity.Info,
                                "MagicNumber",
                                $"Magic number '{value}' found. Consider using a named constant."));
                    }
                }
            }
        }
    }

    private static int calculateComplexity(MethodDeclarationSyntax method)
    {
        var complexity = 1; // Base complexity

        foreach (var node in method.DescendantNodes())
        {
            switch (node)
            {
                case IfStatementSyntax:
                case WhileStatementSyntax:
                case ForStatementSyntax:
                case ForEachStatementSyntax:
                case CaseSwitchLabelSyntax:
                case CatchClauseSyntax:
                case ConditionalExpressionSyntax:
                    complexity++;
                    break;

                case BinaryExpressionSyntax binary when binary.IsKind(SyntaxKind.LogicalAndExpression) ||
                                                        binary.IsKind(SyntaxKind.LogicalOrExpression):
                    complexity++;
                    break;
            }
        }

        return complexity;
    }
}
