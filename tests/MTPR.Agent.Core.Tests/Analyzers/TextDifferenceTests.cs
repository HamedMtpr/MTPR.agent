using MTPR.Agent.Core.Analyzers;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Analyzers;

/// <summary>
/// The difference that a user reads before approving a change: it has to be true for every change, short for a small one, and hide nothing.
/// </summary>
public sealed class TextDifferenceTests : UnitTest
{
    [Theory]
    [InlineData("", "")]
    [InlineData("a\nb\n", "a\nb\n")]
    [InlineData("a\r\nb", "a\r\nb")]
    public void Between_Should_BeEmpty_When_NothingChanges(string before, string after)
    {
        TextDifference.Between(before, after).Should().Be(new TextDifference(string.Empty, 0, 0));
    }

    [Fact]
    public void Between_Should_ShowEveryLine_When_AFileIsNewOrGone()
    {
        TextDifference.Between("", "a\nb\n").Should().Be(new TextDifference("@@ -0,0 +1,2 @@\n+a\n+b", 2, 0));
        TextDifference.Between("a\n\nb", "").Should().Be(new TextDifference("@@ -1,3 +0,0 @@\n-a\n-\n-b", 0, 3));
    }

    [Fact]
    public void Between_Should_ShowTheLinesAroundAChange()
    {
        var before = lines(1, 9);

        var actual = TextDifference.Between(before, before.Replace("line 5\n", "changed\nand added\n", StringComparison.Ordinal));

        actual.AddedLines.Should().Be(2);
        actual.DeletedLines.Should().Be(1);
        actual.Text.Should().Be(
            """
            @@ -2,7 +2,8 @@
             line 2
             line 3
             line 4
            -line 5
            +changed
            +and added
             line 6
             line 7
             line 8
            """.ReplaceLineEndings("\n"));
    }

    [Fact]
    public void Between_Should_ShowChangesTogether_When_TheLinesAroundThemTouch()
    {
        var before = lines(1, 30);

        // Six unchanged lines lie between the first two changes, and seven between the second and the third one.
        var actual = TextDifference.Between(
            before,
            before
                .Replace("line 2\n", "second\n", StringComparison.Ordinal)
                .Replace("line 9\n", string.Empty, StringComparison.Ordinal)
                .Replace("line 17\n", "seventeenth\n", StringComparison.Ordinal));

        actual.Text.Split('\n').Where(line => line.StartsWith("@@", StringComparison.Ordinal)).Should().Equal("@@ -1,12 +1,11 @@", "@@ -14,7 +13,7 @@");
        actual.Text.Should().Contain("\n line 8\n-line 9\n line 10\n line 11\n line 12\n@@");
    }

    [Theory]
    [InlineData("a\r\nb\r\nc\r\n", "a\nb\nc\n", "\\ The line endings of 3 line(s) change.", 0)]
    [InlineData("a\nb\n", "a\nb", "\\ The line endings of 1 line(s) change.", 0)]
    [InlineData("a\r\nb\r\n", "a\nB\n", "\\ The line endings of 1 line(s) change.\n@@ -1,2 +1,2 @@\n a\n-b\n+B", 1)]
    public void Between_Should_CountTheLinesWhoseEndingAloneChanges(string before, string after, string expected, int changedLines)
    {
        // An editor of another system changes every line in this way. Shown as changed lines, they would hide the change that matters.
        TextDifference.Between(before, after).Should().Be(new TextDifference(expected, changedLines, changedLines));
    }

    [Theory]
    [InlineData("if (admin) \u202E{ //", "if (admin) <U+202E>{ //")]
    [InlineData("a\u2066b\u2069", "a<U+2066>b<U+2069>")]
    [InlineData("zero\u200Bwidth", "zero<U+200B>width")]
    [InlineData("\u001B[31mred", "<U+001B>[31mred")]
    [InlineData("old\rMac", "old<U+000D>Mac")]
    [InlineData("line\u2028separator", "line<U+2028>separator")]
    [InlineData("paragraph\u2029separator", "paragraph<U+2029>separator")]
    [InlineData("tag\U000E0041", "tag<U+E0041>")]
    public void Between_Should_MakeHiddenCharactersVisible(string line, string expected)
    {
        TextDifference.Between("", line).Text.Should().Be($"@@ -0,0 +1,1 @@\n+{expected}");
    }

    [Theory]
    [InlineData("\tindented")]
    [InlineData("نمایش پیام\u200Cها")]
    [InlineData("\u200Eleft\u200F right \u200D")]
    [InlineData("\u0600\u06DD")]
    [InlineData("emoji 😀")]
    public void Between_Should_KeepTheCharactersThatATextNeeds(string line)
    {
        TextDifference.Between("", line).Text.Should().Be($"@@ -0,0 +1,1 @@\n+{line}");
    }

    [Fact]
    public void Between_Should_FindTheShortestDifference()
    {
        var actual = TextDifference.Between("a\nb\nc\na\nb\nb\na\n", "c\nb\na\nb\na\nc\n");

        // The example of the paper of Myers, whose shortest difference has five lines.
        (actual.AddedLines + actual.DeletedLines).Should().Be(5);
        apply("a\nb\nc\na\nb\nb\na\n", actual.Text).Should().Equal("c", "b", "a", "b", "a", "c");
    }

    [Fact]
    public void Between_Should_LeadFromOneVersionToTheOther_ForAnyTexts()
    {
        var random = new Random(20261225);

        for (var round = 0; round < 500; round++)
        {
            var before = randomLines(random);
            var after = randomLines(random);

            var actual = TextDifference.Between(join(before), join(after));

            apply(join(before), actual.Text).Should().Equal(after, "'{0}' becomes '{1}'", string.Join(',', before), string.Join(',', after));
            (after.Count - before.Count).Should().Be(actual.AddedLines - actual.DeletedLines);
        }
    }

    [Fact]
    public void Between_Should_StillBeTrue_When_TooManyLinesDifferForTheShortestDifference()
    {
        var before = string.Concat(Enumerable.Range(1, 5_000).Select(number => $"line {number}\n"));
        var after = string.Concat(Enumerable.Range(1, 5_000).Select(number => number % 5 == 0 ? $"changed {number}\n" : $"line {number}\n"));

        var actual = TextDifference.Between(before, after);

        // The first four lines are the same in both versions, and everything after them is shown as replaced.
        actual.DeletedLines.Should().Be(4_996);
        actual.AddedLines.Should().Be(4_996);
        apply(before, actual.Text).Should().Equal(after.TrimEnd('\n').Split('\n'));
    }

    private static string lines(int first, int last) => string.Concat(Enumerable.Range(first, last - first + 1).Select(number => $"line {number}\n"));

    private static List<string> randomLines(Random random) =>
        [.. Enumerable.Range(0, random.Next(0, 25)).Select(_ => random.Next(0, 5).ToString(System.Globalization.CultureInfo.InvariantCulture))];

    private static string join(List<string> texts) => string.Concat(texts.Select(text => $"{text}\n"));

    /// <summary>
    /// Applies a difference as a patch program does: it takes the unchanged lines from the old version, and checks that the lines of the difference are there.
    /// </summary>
    private static List<string> apply(string before, string difference)
    {
        var old = before.Length == 0 ? [] : before.TrimEnd('\n').Split('\n');
        List<string> result = [];
        var position = 0;

        foreach (var line in difference.Length == 0 ? [] : difference.Split('\n'))
        {
            if (line.StartsWith("@@", StringComparison.Ordinal))
            {
                var range = line.Split(' ')[1][1..].Split(',').Select(number => int.Parse(number, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                var start = range[1] == 0 ? range[0] : range[0] - 1;

                result.AddRange(old[position..start]);
                position = start;
            }
            else if (line[0] == '+')
            {
                result.Add(line[1..]);
            }
            else
            {
                line[0].Should().BeOneOf(' ', '-');
                line[1..].Should().Be(old[position]);

                if (line[0] == ' ')
                {
                    result.Add(line[1..]);
                }

                position++;
            }
        }

        result.AddRange(old[position..]);

        return result;
    }
}
