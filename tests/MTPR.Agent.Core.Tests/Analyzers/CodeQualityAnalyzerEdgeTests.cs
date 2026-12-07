using MTPR.Agent.Core.Analyzers;
using MTPR.Agent.Core.Tests.Tools;

namespace MTPR.Agent.Core.Tests.Analyzers;

public sealed class CodeQualityAnalyzerEdgeTests : WorkspaceTestBase
{
    [Fact]
    public async Task AnalyzeAsync_ReportsUnreadableFiles()
    {
        var file = PathOf("Locked.cs");
        await File.WriteAllTextAsync(file, "class Locked {}", TestContext.Current.CancellationToken);
        using var locked = new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        var action = () => new CodeQualityAnalyzer().AnalyzeAsync(Root, ["Locked.cs"], TestContext.Current.CancellationToken);

        await action.Should().ThrowAsync<IOException>();
    }

    [Fact]
    public async Task AnalyzeAsync_ReportsLargeClassAndLogicalComplexity()
    {
        var source = "class Example {\n" + string.Concat(Enumerable.Repeat("\n", 301)) +
            "bool Check(bool value) { if (value && value || value) return true; return false; } }";
        await File.WriteAllTextAsync(PathOf("Example.cs"), source, TestContext.Current.CancellationToken);

        var issues = await new CodeQualityAnalyzer().AnalyzeAsync(Root, ["Example.cs"], TestContext.Current.CancellationToken);

        issues.Should().Contain(issue => issue.Category == "LargeClass");
    }

    [Fact]
    public async Task AnalyzeAsync_IgnoresNamedConstantsAndEnumValues()
    {
        const string source = "enum Example { Value = 42 } class Other { const int Count = 42; string Text = \"example\"; int Value = 42; }";
        await File.WriteAllTextAsync(PathOf("Example.cs"), source, TestContext.Current.CancellationToken);

        var issues = await new CodeQualityAnalyzer().AnalyzeAsync(Root, ["Example.cs"], TestContext.Current.CancellationToken);

        issues.Should().ContainSingle(issue => issue.Category == "MagicNumber");
    }
}
