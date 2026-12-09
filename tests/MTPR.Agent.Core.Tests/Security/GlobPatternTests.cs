using MTPR.Agent.Core.Security;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Security;

public sealed class GlobPatternTests : UnitTest
{
    [Theory]
    [InlineData("src/App.cs", "src/App.cs", true)]
    [InlineData("src/App.cs", "SRC/app.CS", true)]
    [InlineData("src/App.cs", "src/App.csx", false)]
    [InlineData("*.cs", "App.cs", true)]
    [InlineData("*.cs", "src/App.cs", false)]
    [InlineData("src/*.cs", "src/App.cs", true)]
    [InlineData("src/*.cs", "src/core/App.cs", false)]
    [InlineData("src/?.cs", "src/A.cs", true)]
    [InlineData("src/?.cs", "src/AB.cs", false)]
    [InlineData("src/?.cs", "src//.cs", false)]
    [InlineData("src/**", "src", true)]
    [InlineData("src/**", "src/App.cs", true)]
    [InlineData("src/**", "src/core/deep/App.cs", true)]
    [InlineData("src/**", "srcs/App.cs", false)]
    [InlineData("**/.env", ".env", true)]
    [InlineData("**/.env", "config/local/.env", true)]
    [InlineData("**/.env", "config/.environment", false)]
    [InlineData("**/*.pem", "keys/server.pem", true)]
    [InlineData("src/**/bin/**", "src/bin", true)]
    [InlineData("src/**/bin/**", "src/App/bin/Debug/App.dll", true)]
    [InlineData("src/**/bin/**", "src/App/obj/App.dll", false)]
    [InlineData("**", ".", true)]
    [InlineData("**", "any/where.txt", true)]
    [InlineData("docs/**.md", "docs/guides/setup.md", true)]
    [InlineData("a/**b", "a/x/yb", true)]
    [InlineData("a+b(1).txt", "a+b(1).txt", true)]
    [InlineData("a+b(1).txt", "aab(1).txt", false)]
    public void ForPath_Should_MatchSegmentBySegment(string pattern, string path, bool expected)
    {
        GlobPattern.ForPath(pattern).IsMatch(path).Should().Be(expected);
    }

    [Theory]
    [InlineData(@"src\**", "src/App.cs")]
    [InlineData("./src/**", "src/App.cs")]
    [InlineData("src/", "src")]
    public void ForPath_Should_ReadThePatternAsAPath(string pattern, string path)
    {
        GlobPattern.ForPath(pattern).IsMatch(path).Should().BeTrue();
    }

    [Theory]
    [InlineData("dotnet test*", "dotnet test tests/App.Tests.csproj --no-build", true)]
    [InlineData("dotnet test*", "DOTNET TEST", true)]
    [InlineData("dotnet test*", "dotnet build", false)]
    [InlineData("git *", "git push origin main", true)]
    [InlineData("commit", "commit", true)]
    [InlineData("commit", "commit-all", false)]
    [InlineData("c?mmit", "commit", true)]
    [InlineData("c?mmit", "cmmit", false)]
    [InlineData("*", "", true)]
    [InlineData("echo (a|b).", "echo (a|b).", true)]
    [InlineData("echo (a|b).", "echo a!", false)]
    public void ForText_Should_LetAStarStandForAnyCharacters(string pattern, string text, bool expected)
    {
        GlobPattern.ForText(pattern).IsMatch(text).Should().Be(expected);
    }

    [Fact]
    public void ForText_Should_MatchTextOfSeveralLines()
    {
        GlobPattern.ForText("git commit*").IsMatch("git commit -m first\nsecond").Should().BeTrue();
    }

    [Fact]
    public void IsMatch_Should_AnswerAtOnce_WhateverThePatternLooksLike()
    {
        // An engine that tries every way to spread the text over the stars would not finish in a lifetime.
        var text = new string('a', 20_000);
        var pattern = string.Concat(Enumerable.Repeat("*a", 30)) + "*b";

        GlobPattern.ForText(pattern).IsMatch(text).Should().BeFalse();
        GlobPattern.ForPath(pattern).IsMatch(text).Should().BeFalse();
        GlobPattern.ForText(pattern).IsMatch(text + "b").Should().BeTrue();
    }

    [Theory]
    [InlineData(@"src\core\App.cs", "src/core/App.cs")]
    [InlineData("./././src", "src")]
    [InlineData("src/core/", "src/core")]
    [InlineData("/", "/")]
    [InlineData(".", ".")]
    [InlineData("", "")]
    public void NormalizePath_Should_WriteAPathInOneForm(string path, string expected)
    {
        GlobPattern.NormalizePath(path).Should().Be(expected);
    }
}
