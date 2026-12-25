using System.Text.Json;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Models.Repositories;
using MTPR.Agent.Core.Monitoring;
using MTPR.Agent.Core.Security;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Monitoring;

/// <summary>
/// What the log and an approval show of a tool call: no secret, and not more than can be kept for every call.
/// </summary>
public sealed class ToolCallDetailsTests : UnitTest
{
    private const string secret = "sk-live-1234567890";

    private readonly ToolCallDetails details = new(new SecretRedactor([secret, "-----BEGIN KEY-----\nMIIEvQIBADANBg\n-----END KEY-----", "98765432"]));

    [Fact]
    public void Prepare_Should_KeepAShortCallAsItIs()
    {
        var call = new ToolCallReport("call-1-1", "edit_file", JsonElement.Parse("""{"path":"src/A.cs","edits":[{"old_text":"a","new_text":"b","replace_all":true}],"n":1.50,"x":null}"""))
        {
            ParentId = "call-1",
            Status = ToolStatus.Succeeded,
            Result = "Applied 1 edit(s) to 'src/A.cs'.",
            Changes = [new("src/A.cs", FileChangeType.Modified, 1, 1, "@@ -1,1 +1,1 @@\n-a\n+b")],
            Diagnostics = [new("src/A.cs", 1, 2, "error", "CS1002", "; expected")],
            Tests = new(3, 1, 1, [new("Orders.Total", "Expected 3.")])
        };

        var actual = details.Prepare(call);

        actual.Should().BeEquivalentTo(call, options => options.Excluding(report => report.Arguments));
        actual.Arguments.GetRawText().Should().Be(call.Arguments.GetRawText());
    }

    [Fact]
    public void Prepare_Should_KeepACallThatRuns_WithoutAnOutcome()
    {
        var actual = details.Prepare(new("call-1-1", "read_file", JsonElement.Parse("{}")));

        actual.Status.Should().BeNull();
        actual.Result.Should().BeNull();
        actual.Tests.Should().BeNull();
        actual.Changes.Should().BeEmpty();
    }

    [Fact]
    public void Prepare_Should_RemoveSecrets_FromEveryPart()
    {
        var call = new ToolCallReport("call-1-1", "run_command", JsonElement.Parse($$"""{"{{secret}}":["{{secret}}",98765432,12345678]}"""))
        {
            Result = $"printed {secret}",
            Changes =
            [
                new($"{secret}.txt", FileChangeType.Renamed, 1, 1, $"@@ -1,3 +1,3 @@\n-{secret}\n+-----BEGIN KEY-----\n+MIIEvQIBADANBg\n+-----END KEY-----") { OldPath = $"old/{secret}" }
            ],
            Diagnostics = [new($"{secret}.cs", 1, 1, "error", "CS1", $"'{secret}'")],
            Tests = new(1, 1, 0, [new($"Test({secret})", $"Expected {secret}.")])
        };

        var actual = details.Prepare(call);

        actual.Arguments.GetRawText().Should().Be("""{"[secret removed]":["[secret removed]","[secret removed]",12345678]}""");
        actual.Result.Should().Be("printed [secret removed]");
        actual.Changes.Should().Equal(
            new FileChange(
                "[secret removed].txt",
                FileChangeType.Renamed,
                1,
                1,
                "@@ -1,3 +1,3 @@\n-[secret removed]\n+[secret removed]\n+[secret removed]\n+[secret removed]") { OldPath = "old/[secret removed]" });
        actual.Diagnostics.Should().Equal(new BuildDiagnostic("[secret removed].cs", 1, 1, "error", "CS1", "'[secret removed]'"));
        actual.Tests!.Failures.Should().Equal(new TestFailure("Test([secret removed])", "Expected [secret removed]."));
    }

    [Fact]
    public void Prepare_Should_ShowWhatAScreenWouldHide()
    {
        var call = new ToolCallReport("call-1-1", "run_command", JsonSerializer.SerializeToElement(new { command = "echo \u202Eoops\r\nsecond" }))
        {
            Changes = [new("a\u200B.txt", FileChangeType.Renamed, 0, 0, string.Empty) { OldPath = "\u001Bb.txt" }]
        };

        var actual = details.Prepare(call);

        actual.Arguments.GetProperty("command").GetString().Should().Be("echo <U+202E>oops\nsecond");
        actual.Changes.Should().Equal(new FileChange("a<U+200B>.txt", FileChangeType.Renamed, 0, 0, string.Empty) { OldPath = "<U+001B>b.txt" });
    }

    [Fact]
    public void Prepare_Should_RemoveASecret_ThatACutWouldHaveSplit()
    {
        // Cut first, the beginning of the secret would stay, and nothing would find it any more.
        var call = new ToolCallReport("call-1-1", "write_file", JsonSerializer.SerializeToElement(new { content = new string('x', 490) + secret }))
        {
            Result = new string('y', 4_995) + secret + new string('z', 9_000)
        };

        var actual = details.Prepare(call);

        actual.Arguments.GetRawText().Should().NotContain("sk-live");
        actual.Result.Should().NotContain("sk-live").And.NotContain("567890").And.Contain("characters were removed here");
        actual.Result!.Length.Should().BeInRange(10_000, 10_200);
    }

    [Fact]
    public void Prepare_Should_ShortenLongArguments_AndKeepAPathReadable_WhereverItStands()
    {
        var path = $"src/{new string('p', 150)}/A.cs";
        var arguments = JsonSerializer.SerializeToElement(new
        {
            edits = Enumerable.Range(1, 10).Select(number => new { old_text = new string('a', 2_000), new_text = $"{number}" }),
            path
        });

        var actual = details.Prepare(new("call-1-1", "edit_file", arguments)).Arguments;

        // The long texts share a limit. When it is used up, a text is cut earlier, but not so early that a path is lost.
        var edits = actual.GetProperty("edits").EnumerateArray().Select(edit => edit.GetProperty("old_text").GetString()!).ToList();
        edits[0].Should().Be(new string('a', 500) + " [...]");
        edits[^1].Should().Be(new string('a', 200) + " [...]");
        actual.GetProperty("edits")[9].GetProperty("new_text").GetString().Should().Be("10");
        actual.GetProperty("path").GetString().Should().Be(path);
    }

    [Fact]
    public void Prepare_Should_CountTheValuesThatItLeavesOut()
    {
        var arguments = JsonSerializer.SerializeToElement(new { numbers = Enumerable.Range(1, 200), after = 1, more = 2 });

        var actual = details.Prepare(new("call-1-1", "extension", arguments)).Arguments;

        // The object and the list are values as well, so 98 of the numbers are left.
        var numbers = actual.GetProperty("numbers");
        numbers.GetArrayLength().Should().Be(99);
        numbers[97].GetInt32().Should().Be(98);
        numbers[98].GetString().Should().Be("102 more value(s) are not shown.");
        actual.GetProperty("[...]").GetString().Should().Be("2 more value(s) are not shown.");
        actual.TryGetProperty("after", out _).Should().BeFalse();
    }

    [Theory]
    [InlineData("""{"path":"a","path":"b"}""", """{"path":"b"}""")]
    [InlineData("""{"text":"\ud800"}""", """
        "{\u0022text\u0022:\u0022\\ud800\u0022}"
        """)]
    [InlineData("[]", "[]")]
    public void Prepare_Should_ShowArgumentsThatAModelWroteBadly(string arguments, string expected)
    {
        var actual = details.Prepare(new("call-1-1", "read_file", JsonElement.Parse(arguments))).Arguments;

        JsonElement.DeepEquals(actual, JsonElement.Parse(expected)).Should().BeTrue(actual.GetRawText());
    }

    [Fact]
    public void Prepare_Should_CutALongDifference_AfterAWholeLine()
    {
        var difference = "@@ -0,0 +1,3000 @@\n" + string.Join('\n', Enumerable.Range(1, 3_000).Select(number => $"+line {number:0000}"));

        var actual = details.Prepare(callThatChanges(new FileChange("a.txt", FileChangeType.Added, 3_000, 0, difference))).Changes.Should().ContainSingle().Which;

        // The numbers of the lines tell the whole change; the difference says how much of it is missing.
        var lines = actual.Difference!.Split('\n');
        actual.AddedLines.Should().Be(3_000);
        actual.Difference.Length.Should().BeInRange(19_900, 20_100);
        lines[^2].Should().Be($"+line {lines.Length - 2:0000}");
        lines[^1].Should().Be($"\\ {3_001 - (lines.Length - 1)} more line(s) are not shown.");
    }

    [Fact]
    public void Prepare_Should_ShareTheLimitOfTheDifference_AmongTheChangesOfACall()
    {
        var large = "@@ -0,0 +1,400 @@\n" + string.Join('\n', Enumerable.Repeat($"+{new string('x', 99)}", 400));

        var actual = details.Prepare(callThatChanges(
            new("a.txt", FileChangeType.Added, 400, 0, large),
            new("b.txt", FileChangeType.Added, 2, 0, $"@@ -0,0 +1,2 @@\n+{new string('b', 99)}\n+b"),
            new("c.txt", FileChangeType.Renamed, 0, 0, string.Empty) { OldPath = "d.txt" },
            new("e.bin", FileChangeType.Modified, 0, 0, null))).Changes;

        actual.Select(change => change.Difference?.Split('\n')[^1]).Should().Equal(
            "\\ 203 more line(s) are not shown.",
            "\\ 2 more line(s) are not shown.",
            string.Empty,
            null);
    }

    [Fact]
    public void Prepare_Should_ShortenALongLine()
    {
        var actual = details.Prepare(callThatChanges(new FileChange("a.min.js", FileChangeType.Added, 1, 0, $"@@ -0,0 +1,1 @@\n+{new string('x', 5_000)}"))).Changes[0];

        actual.Difference.Should().Be($"@@ -0,0 +1,1 @@\n+{new string('x', 999)} [...]");
    }

    [Fact]
    public void Prepare_Should_CountTheChangesThatItLeavesOut()
    {
        var changes = Enumerable.Range(1, 250).Select(number => new FileChange($"{number}.txt", FileChangeType.Modified, 0, 0, null)).ToArray();

        var actual = details.Prepare(callThatChanges(changes) with { FurtherChanges = 5 });

        actual.Changes.Should().HaveCount(200);
        actual.FurtherChanges.Should().Be(55);
    }

    [Fact]
    public void Prepare_Should_ShortenTheMessagesOfTheCompilerAndOfTheTests()
    {
        var call = new ToolCallReport("call-1-1", "run_tests", JsonElement.Parse("{}"))
        {
            Diagnostics = [new("A.cs", 1, 1, "error", "CS1", new string('m', 2_000))],
            Tests = new(1, 1, 0, [new("Test", new string('m', 2_000))])
        };

        var actual = details.Prepare(call);

        actual.Diagnostics[0].Message.Should().HaveLength(1_006);
        actual.Tests!.Failures[0].Message.Should().HaveLength(1_006);
    }

    [Fact]
    public void PrepareForApproval_Should_ShowMoreOfAChange_WithoutSecrets()
    {
        var difference = "@@ -0,0 +1,3001 @@\n" + string.Join('\n', Enumerable.Repeat("+a line of the change", 3_000)) + $"\n+{secret}";
        var changes = Enumerable.Range(1, 250).Select(number => new FileChange($"{number}.txt", FileChangeType.Modified, 1, 0, "@@ -0,0 +1,1 @@\n+a"));

        var actual = details.PrepareForApproval([new("a.txt", FileChangeType.Added, 3_001, 0, difference), .. changes]);

        // Who approves a change sees all of it, unless it is larger than anybody reads.
        actual.Should().HaveCount(251);
        actual[0].Difference.Should().Be(difference.Replace(secret, "[secret removed]", StringComparison.Ordinal));
    }

    private static ToolCallReport callThatChanges(params FileChange[] changes) =>
        new("call-1-1", "write_file", JsonElement.Parse("{}")) { Status = ToolStatus.Succeeded, Result = "ok", Changes = changes };
}
