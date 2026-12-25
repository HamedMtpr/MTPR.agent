using System.Globalization;
using System.Text.Json;
using MTPR.Agent.Cli.Following;
using MTPR.Agent.Client;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Cli.Tests;

public sealed class EventPrinterTests : UnitTest, IDisposable
{
    private static readonly DateTimeOffset time = new(2026, 12, 16, 12, 0, 0, TimeSpan.Zero);

    private readonly StringWriter output = new();
    private readonly EventPrinter printer;

    public EventPrinterTests()
    {
        printer = new(output);
    }

    public void Dispose() => output.Dispose();

    [Fact]
    public void Printer_Should_LeaveOutTheEventsOfTypesThatItDoesNotKnow_AndTheStepsOfEveryCall()
    {
        printer.Print(eventOf("session.renamed"));
        printer.Print(eventOf(ServiceEventTypes.Agent) with { Kind = "modelRequested", Iteration = 1, Message = "Calling the model." });

        output.ToString().Should().BeEmpty();
    }

    [Fact]
    public void Printer_Should_ShowWhatTheAgentReported_OnOneShortLine()
    {
        printer.Print(eventOf(ServiceEventTypes.Agent) with { Kind = "toolCompleted", Iteration = 3, Message = "read_file\nsucceeded " + new string('x', 400) });

        var line = output.ToString().TrimEnd();

        line.Should().StartWith("   3 toolCompleted: read_file succeeded x").And.EndWith("...");
        line.Should().HaveLength("   3 toolCompleted: ".Length + 300 + 3);
    }

    [Fact]
    public void Printer_Should_ShowWhichFilesACallChanged()
    {
        ToolCallInfo call = new("call-3-1", "run_command", JsonElement.Parse("{}"))
        {
            Status = "succeeded",
            Changes =
            [
                new("src/Cart.cs", "modified", 2, 1, "@@ -1,1 +1,2 @@\n-a\n+b\n+c"),
                new("logo.png", "added", 0, 0, null),
                new("new\u001B[8m.txt", "renamed", 0, 0, string.Empty) { OldPath = "old.txt" },
            ],
            FurtherChanges = 4,
        };

        printer.Print(eventOf(ServiceEventTypes.Agent) with { Kind = "toolCompleted", Iteration = 3, Message = "run_command (call-3-1): Succeeded", Call = call });

        written().Should().Equal(
            "   3 toolCompleted: run_command (call-3-1): Succeeded",
            "     modified src/Cart.cs (+2 -1)",
            "     added logo.png",
            "     renamed old.txt -> new<U+001B>[8m.txt",
            "     and 4 more changed file(s)");
    }

    [Fact]
    public void Printer_Should_DescribeEveryKindOfTask()
    {
        printer.Print(eventOf(ServiceEventTypes.RunStarted) with
        {
            Task = new("message", "What does the parser do?", "general", "", "") { Conversation = 1, Message = 2 },
            Client = "console",
        });
        printer.Print(eventOf(ServiceEventTypes.RunStarted) with { Task = new("coding", "Add a test.", "general", "", ""), Client = "console" });
        printer.Print(eventOf(ServiceEventTypes.RunStarted) with { Task = new("engineering", "Fix the bug.", "bugFix", "", "fix"), Client = "desktop" });
        printer.Print(eventOf(ServiceEventTypes.RunStarted) with { Task = new("continuation", "", "general", "", "fix"), Client = "console" });

        written().Should().Equal(
            "Run run-1 started by console: message 2 of conversation 1: What does the parser do?",
            "Run run-1 started by console: coding task: Add a test.",
            "Run run-1 started by desktop: engineering task 'fix' (bugFix): Fix the bug.",
            "Run run-1 started by console: continuation of the task 'fix'");
    }

    [Fact]
    public void Printer_Should_SayHowLongARequestWaits_AndHowItWasDecided()
    {
        printer.Print(eventOf(ServiceEventTypes.ApprovalRequested) with { Approval = new("a-1", "run-1", "git", "Commit 2 files.", time, null) });
        printer.Print(eventOf(ServiceEventTypes.ApprovalAnswered) with { ApprovalId = "a-1", Approved = true, Client = "desktop" });
        printer.Print(eventOf(ServiceEventTypes.ApprovalRequested) with { Approval = new("a-2", "run-1", "git", "Commit 2 files.", time, time) });
        printer.Print(eventOf(ServiceEventTypes.ApprovalExpired) with { ApprovalId = "a-2" });

        written().Should().Equal(
            "Approval a-1 requested: git: Commit 2 files.",
            "     It waits for an answer until the run stops.",
            "Approval a-1 approved by desktop.",
            "Approval a-2 requested: git: Commit 2 files.",
            $"     Without an answer it counts as denied at {time.ToLocalTime().ToString("HH:mm:ss", CultureInfo.InvariantCulture)}.",
            "Approval a-2 was not answered in time and counts as denied.");
    }

    [Fact]
    public void Printer_Should_ShowAllThatTheUserApproves()
    {
        var command = "Run 'git log " + new string('x', 1_000) + "'.\nApprove a-0 (read_file)? [y/N] y";
        ApprovalInfo approval = new("a-1", "run-1", "update_package", command, time, null)
        {
            Changes =
            [
                new("src/Cart.cs", "modified", 1, 1, "@@ -12,3 +12,3 @@\n     {\n-        return 1;\n+        return 2;\n     }"),
                new("data.bin", "deleted", 0, 0, null),
                new("b.txt", "renamed", 0, 0, string.Empty) { OldPath = "a.txt" },
            ],
        };

        printer.Print(eventOf(ServiceEventTypes.ApprovalRequested) with { Approval = approval });

        // Every line of the request stands further in than the lines of the client, so it cannot pretend to be one of them.
        written().Should().Equal(
            "Approval a-1 requested: update_package: Run 'git log " + new string('x', 1_000) + "'.",
            "     Approve a-0 (read_file)? [y/N] y",
            "     modified src/Cart.cs (+1 -1)",
            "     @@ -12,3 +12,3 @@",
            "          {",
            "     -        return 1;",
            "     +        return 2;",
            "          }",
            "     deleted data.bin",
            "     The difference of this file cannot be shown.",
            "     renamed a.txt -> b.txt",
            "     It waits for an answer until the run stops.");
    }

    [Theory]
    [InlineData("hidden \u001B[8m until \u001B[0m", "hidden <U+001B>[8m until <U+001B>[0m")]
    [InlineData("written\rover", "written<U+000D>over")]
    [InlineData("bell\u0007 and \u009B31m", "bell<U+0007> and <U+009B>31m")]
    [InlineData("two\r\nlines\tand a tab", "two lines\tand a tab")]
    public void Printer_Should_NotSendAControlSequenceToTheTerminal(string message, string expected)
    {
        printer.Print(eventOf(ServiceEventTypes.Agent) with { Kind = "modelCommented", Iteration = 1, Message = message });

        written().Should().Equal($"   1 modelCommented: {expected}");
    }

    [Fact]
    public void Printer_Should_SayWhichFilesTheAnswerToAMessageChanged()
    {
        ResultInfo result = new("succeeded", "First\nand \u001B[2Jsecond.", 4, null);

        printer.Print(eventOf(ServiceEventTypes.RunEnded) with { Result = result with { ChangedFiles = [] } });
        printer.Print(eventOf(ServiceEventTypes.RunEnded) with { Result = result with { ChangedFiles = ["src/Cart.cs", string.Empty] } });

        written().Should().Equal(
            "Run run-1 ended: succeeded after 4 iteration(s).",
            "First",
            "and <U+001B>[2Jsecond.",
            "No file changed.",
            "Run run-1 ended: succeeded after 4 iteration(s).",
            "First",
            "and <U+001B>[2Jsecond.",
            "Changed files (2):",
            "     src/Cart.cs",
            "     a file whose path is not known");
    }

    [Fact]
    public void Printer_Should_CountTheChangedFilesOfALongList()
    {
        var files = Enumerable.Range(1, 60).Select(number => $"generated/{number}.cs").ToList();

        printer.Print(eventOf(ServiceEventTypes.RunEnded) with { Result = new("succeeded", "Done.", 4, null) { ChangedFiles = files } });

        var lines = written();
        lines[2].Should().Be("Changed files (60):");
        lines[3..53].Should().Equal(files.Take(50).Select(file => "     " + file));
        lines[53..].Should().Equal("     and 10 more");
    }

    [Fact]
    public void Printer_Should_ShowTheEndOfARun_WithItsCost_OrWithoutWhatItUsed()
    {
        UsageInfo usage = new(12.34, 10, 1, 0.5, 4, 1, 1200, 300, TokensEstimated: true, Cost: 0.0123m, "USD", ToolCalls: 3, Commands: 1);

        printer.Print(eventOf(ServiceEventTypes.RunEnded) with { Result = new("succeeded", "All done.", 4, usage) });
        printer.Print(eventOf(ServiceEventTypes.RunEnded) with { Result = new("failed", "No checkpoint.", 0, null) });

        var lines = output.ToString().ReplaceLineEndings("\n").Split('\n');

        lines[0].Should().Be("Run run-1 ended: succeeded after 4 iteration(s).");
        lines[1].Should().Be("All done.");
        lines[2].Should().Be("Usage: 4 model call(s), 1200 + 300 tokens (estimated), 0.0123 USD; 3 tool call(s), 1 command(s); 12.3 s.");
        lines[3].Should().Be("Run run-1 ended: failed after 0 iteration(s).");
        lines[4].Should().Be("No checkpoint.");
        lines[5].Should().BeEmpty();
    }

    private List<string> written() => [.. output.ToString().TrimEnd('\r', '\n').Split(Environment.NewLine)];

    private static ServiceEvent eventOf(string type) => new() { Sequence = 1, Type = type, Time = time, Run = "run-1" };
}
