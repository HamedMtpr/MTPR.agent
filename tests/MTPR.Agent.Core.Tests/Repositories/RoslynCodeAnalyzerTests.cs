using MTPR.Agent.Core.Analyzers;

namespace MTPR.Agent.Core.Tests.Repositories;

public sealed class RoslynCodeAnalyzerTests : RepositoryTestBase
{
    [Fact]
    public async Task AnalyzeAsync_Should_ListDeclaredTypes()
    {
        WriteFile(
            "a.cs",
            """
            namespace Demo;
            public class C { }
            public enum E { }
            public record R;
            """);
        WriteFile("b.cs", "struct S { }");

        var actual = await new RoslynCodeAnalyzer().AnalyzeAsync(
            Root,
            ["a.cs", "b.cs"],
            TestContext.Current.CancellationToken);

        actual[0].Types.Select(type => $"{type.Namespace}.{type.Name}:{type.Kind}").Should().Equal(
            "Demo.C:Class",
            "Demo.E:Enum",
            "Demo.R:Record");
        actual[1].Types.Single().Namespace.Should().BeEmpty();
        actual[1].Types.Single().Kind.Should().Be("Struct");
    }
}
