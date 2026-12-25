using MTPR.Agent.Presentation.Formatting;

namespace MTPR.Agent.Presentation.Tests.Formatting;

public sealed class DifferenceTextTests
{
    [Fact]
    public void Parse_Should_NumberTheLinesOfBothVersions()
    {
        var lines = DifferenceText.Parse("@@ -4,4 +4,5 @@\n public class Sample\n-old\n+new\n+newer\n \n }\n");

        lines.Should().Equal(
            new(DifferenceLineKind.Section, null, null, "@@ -4,4 +4,5 @@"),
            new(DifferenceLineKind.Unchanged, 4, 4, "public class Sample"),
            new(DifferenceLineKind.Deleted, 5, null, "old"),
            new(DifferenceLineKind.Added, null, 5, "new"),
            new(DifferenceLineKind.Added, null, 6, "newer"),
            new(DifferenceLineKind.Unchanged, 6, 7, ""),
            new(DifferenceLineKind.Unchanged, 7, 8, "}"));
        lines.Select(line => (line.Before, line.After, line.Sign)).Should().Equal(
            ("", "", ""), ("4", "4", ""), ("5", "", "-"), ("", "5", "+"), ("", "6", "+"), ("6", "7", ""), ("7", "8", ""));
        lines.Select(line => (line.IsAdded, line.IsDeleted, line.IsRemark)).Should().Equal(
            (false, false, true), (false, false, false), (false, true, false), (true, false, false), (true, false, false), (false, false, false), (false, false, false));
    }

    [Fact]
    public void Parse_Should_ReadTheLinesOfGitBeforeAPartAsRemarks_AndTheOnesAfterTheNextFileAsWell()
    {
        const string difference =
            "Exit code: 0\r\ndiff --git a/a.txt b/a.txt\r\n--- a/a.txt\r\n+++ b/a.txt\r\n@@ -1 +1 @@ class Sample\r\n-before\r\n+after\r\n"
            + "\\ No newline at end of file\r\ndiff --git a/b.txt b/b.txt\r\n--- a/b.txt\r\n+++ b/b.txt\r\n@@ -0,0 +1,2 @@\r\n+-- a comment\r\n+\r\n";

        var lines = DifferenceText.Parse(difference);

        DifferenceText.IsIn(difference).Should().BeTrue();
        lines.Count(line => line.IsRemark).Should().Be(10);
        lines.Select(line => (line.Kind, line.Before, line.After, line.Text)).Should().Equal(
            (DifferenceLineKind.Remark, "", "", "Exit code: 0"),
            (DifferenceLineKind.Remark, "", "", "diff --git a/a.txt b/a.txt"),
            (DifferenceLineKind.Remark, "", "", "--- a/a.txt"),
            (DifferenceLineKind.Remark, "", "", "+++ b/a.txt"),
            (DifferenceLineKind.Section, "", "", "@@ -1 +1 @@ class Sample"),
            (DifferenceLineKind.Deleted, "1", "", "before"),
            (DifferenceLineKind.Added, "", "1", "after"),
            (DifferenceLineKind.Remark, "", "", "No newline at end of file"),
            (DifferenceLineKind.Remark, "", "", "diff --git a/b.txt b/b.txt"),
            (DifferenceLineKind.Remark, "", "", "--- a/b.txt"),
            (DifferenceLineKind.Remark, "", "", "+++ b/b.txt"),
            (DifferenceLineKind.Section, "", "", "@@ -0,0 +1,2 @@"),
            (DifferenceLineKind.Added, "", "1", "-- a comment"),
            (DifferenceLineKind.Added, "", "2", ""));
    }

    [Fact]
    public void Parse_Should_TakeAnEmptyLineInsideAPartForAnEmptyLineOfTheFile()
    {
        DifferenceText.Parse("@@ -1,2 +1,2 @@\n\n-a\n+b\n\nThe result is cut.").Should().Equal(
            new(DifferenceLineKind.Section, null, null, "@@ -1,2 +1,2 @@"),
            new(DifferenceLineKind.Unchanged, 1, 1, ""),
            new(DifferenceLineKind.Deleted, 2, null, "a"),
            new(DifferenceLineKind.Added, null, 2, "b"),
            new(DifferenceLineKind.Remark, null, null, ""),
            new(DifferenceLineKind.Remark, null, null, "The result is cut."));

        // The part promises more lines than there are, and a line of another kind stands between them.
        DifferenceText.Parse("@@ -1,3 +1,3 @@\nx").Select(line => line.Kind).Should().Equal(DifferenceLineKind.Section, DifferenceLineKind.Remark);
        DifferenceText.Parse("@@ -1,2 +1 @@\n a\n b").Select(line => line.Kind).Should().Equal(
            DifferenceLineKind.Section, DifferenceLineKind.Unchanged, DifferenceLineKind.Remark);
    }

    [Theory]
    [InlineData("diff --git a/a.txt b/a.txt", true)]
    [InlineData("Exit code: 0\ndiff --git a/a.txt b/a.txt", true)]
    [InlineData("The command 'diff --git a b' failed.", false)]
    [InlineData("", false)]
    public void IsIn_Should_FindTheBeginningOfADifference(string text, bool expected) => DifferenceText.IsIn(text).Should().Be(expected);

    [Fact]
    public void Texts_Should_BeNeeded()
    {
        var withoutText = () => DifferenceText.IsIn(null!);
        var withoutDifference = () => DifferenceText.Parse(null!);

        withoutText.Should().Throw<ArgumentNullException>();
        withoutDifference.Should().Throw<ArgumentNullException>();
    }
}
