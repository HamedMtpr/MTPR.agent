using System.Reflection;
using MTPR.Agent.Core.Reviewers;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Reviewers;

public sealed class CurrentCoverageEvidenceTests : UnitTest
{
    [Theory]
    [InlineData("simple.cs", "simple.cs")]
    [InlineData(@"file\twith\ttabs.cs", "file\twith\ttabs.cs")]
    [InlineData(@"file\nwith\nnewlines.cs", "file\nwith\nnewlines.cs")]
    [InlineData(@"file\rwith\rcarriage.cs", "file\rwith\rcarriage.cs")]
    [InlineData(@"file\""with\""quotes.cs", "file\"with\"quotes.cs")]
    [InlineData(@"file\\with\\backslash.cs", "file\\with\\backslash.cs")]
    [InlineData(@"src/\330\252\330\263\330\252.cs", "src/تست.cs")]
    public void UnquoteGitPath_DecodesEscapeSequences(string input, string expected)
    {
        var method = typeof(CurrentCoverageEvidence)
            .GetMethod("unquoteGitPath", BindingFlags.NonPublic | BindingFlags.Static);
        method.Should().NotBeNull();

        var result = method!.Invoke(null, new object[] { input });

        result.Should().Be(expected);
    }
}
