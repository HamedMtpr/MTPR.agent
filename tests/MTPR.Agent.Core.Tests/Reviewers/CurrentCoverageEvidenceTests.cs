using System.Reflection;
using MTPR.Agent.Core.Reviewers;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Reviewers;

public sealed class CurrentCoverageEvidenceTests : UnitTest
{
    [Theory]
    [InlineData("simple.cs", "simple.cs")]
    [InlineData("with space.cs", "with space.cs")]
    [InlineData("with\\ttab.cs", "with\ttab.cs")]
    [InlineData("with\\nnewline.cs", "with\nnewline.cs")]
    [InlineData("with\\rcarriage.cs", "with\rcarriage.cs")]
    [InlineData("with\\\"quote.cs", "with\"quote.cs")]
    [InlineData("with\\\\backslash.cs", "with\\backslash.cs")]
    [InlineData("\\320\\244\\320\\260\\320\\271\\320\\273.cs", "Файл.cs")]
    public void UnquoteGitPath_DecodesEscapeSequences(string input, string expected)
    {
        var method = typeof(CurrentCoverageEvidence).GetMethod("unquoteGitPath", BindingFlags.NonPublic | BindingFlags.Static);
        var result = (string)method!.Invoke(null, [input])!;
        
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData("diff --git a/simple.cs b/simple.cs\n", "simple.cs")]
    [InlineData("diff --git \"a/with space.cs\" \"b/with space.cs\"\n", "with space.cs")]
    [InlineData("diff --git \"a/with\\ttab.cs\" \"b/with\\ttab.cs\"\n", "with\ttab.cs")]
    [InlineData("diff --git \"a/with\\\"quote.cs\" \"b/with\\\"quote.cs\"\n", "with\"quote.cs")]
    [InlineData("diff --git \"a/with\\\\back.cs\" \"b/with\\\\back.cs\"\n", "with\\back.cs")]
    [InlineData("diff --git \"a/\\320\\244\\320\\260\\320\\271\\320\\273.cs\" \"b/\\320\\244\\320\\260\\320\\271\\320\\273.cs\"\n", "Файл.cs")]
    public void ExtractChangedFiles_ParsesGitDiffHeaders(string diff, string expectedPath)
    {
        var method = typeof(CurrentCoverageEvidence).GetMethod("extractChangedFiles", BindingFlags.NonPublic | BindingFlags.Static);
        var files = new HashSet<string>();
        method!.Invoke(null, [diff, files]);
        
        files.Should().ContainSingle().Which.Should().Be(expectedPath);
    }
}
