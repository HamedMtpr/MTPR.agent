using Mtpr.TestUtilities;
using MTPR.Agent.Core.Analyzers;

namespace MTPR.Agent.Core.Tests.Repositories;

public sealed class SourceTreeAnalyzerTests : UnitTest
{
    [Fact]
    public void Analyze_Should_CountByExtensionAndTopLevelDirectory()
    {
        var actual = new SourceTreeAnalyzer().Analyze(["README.MD", "LICENSE", "src/a.cs", "src/x/b.cs"]);

        actual.TotalFiles.Should().Be(4);
        actual.FilesByExtension.Should().Equal(
            new Dictionary<string, int>
            {
                ["(none)"] = 1,
                [".cs"] = 2,
                [".md"] = 1,
            });
        actual.FilesByTopLevelDirectory.Should().Equal(
            new Dictionary<string, int>
            {
                ["(root)"] = 2,
                ["src"] = 2,
            });
    }
}
