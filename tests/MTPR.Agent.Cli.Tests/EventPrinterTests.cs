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
    public void Printer_Should_DescribeEveryKindOfTask()
    {
        printer.Print(eventOf(ServiceEventTypes.RunStarted) with { Task = new("engineering", "Fix the bug.", "bugFix", "", "fix"), Client = "desktop" });
        printer.Print(eventOf(ServiceEventTypes.RunStarted) with { Task = new("continuation", "", "general", "", "fix"), Client = "console" });

        output.ToString().Should().Contain("Run run-1 started by desktop: engineering task 'fix' (bugFix): Fix the bug.")
            .And.Contain("Run run-1 started by console: continuation of the task 'fix'");
    }

    [Fact]
    public void Printer_Should_SayHowLongARequestWaits_AndHowItWasDecided()
    {
        printer.Print(eventOf(ServiceEventTypes.ApprovalRequested) with { Approval = new("a-1", "run-1", "git", "Commit 2 files.", time, null) });
        printer.Print(eventOf(ServiceEventTypes.ApprovalAnswered) with { ApprovalId = "a-1", Approved = true, Client = "desktop" });
        printer.Print(eventOf(ServiceEventTypes.ApprovalExpired) with { ApprovalId = "a-2" });

        output.ToString().Should().Contain("Approval a-1 requested: git: Commit 2 files. It waits for an answer until the run stops.")
            .And.Contain("Approval a-1 approved by desktop.")
            .And.Contain("Approval a-2 was not answered in time and counts as denied.");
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

    private static ServiceEvent eventOf(string type) => new() { Sequence = 1, Type = type, Time = time, Run = "run-1" };
}
