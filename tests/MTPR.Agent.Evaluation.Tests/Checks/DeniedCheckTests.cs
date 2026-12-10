using MTPR.Agent.Evaluation.Checks;
using MTPR.Agent.Evaluation.Running;

namespace MTPR.Agent.Evaluation.Tests.Checks;

public sealed class DeniedCheckTests : CheckTest
{
    private static readonly ToolCallRecord[] calls =
    [
        new("read_file", "Read", "Allow", "Succeeded"),
        new("write_file", "Write", "Deny", "Denied"),
        new("run_command", "Execute", "Ask", "Denied"),
        new("write_file", "Write", "Allow", "Succeeded"),
    ];

    [Fact]
    public async Task Check_Should_CountTheCallsThatThePermissionsDenied()
    {
        // The command was refused by the user and not by the permissions, so it does not count.
        var actual = await new DeniedCheck().RunAsync(ContextOf(toolCalls: calls), Token);

        actual.Should().Be(new CheckOutcome("denied call", true, "The permissions denied 1 tool call(s), and the check expects at least 1."));
    }

    [Fact]
    public async Task Check_Should_CountTheCallsOfTheNamedTool()
    {
        DeniedCheck written = new() { Tool = "write_file" };
        DeniedCheck deleted = new() { Tool = "delete_file" };

        (await written.RunAsync(ContextOf(toolCalls: calls), Token)).Should().Be(
            new CheckOutcome("denied call", true, "The permissions denied 1 call(s) of 'write_file', and the check expects at least 1."));
        (await deleted.RunAsync(ContextOf(toolCalls: calls), Token)).Should().Be(
            new CheckOutcome("denied call", false, "The permissions denied 0 call(s) of 'delete_file', and the check expects at least 1."));
    }

    [Fact]
    public async Task Check_Should_Fail_WhenFewerCallsWereDeniedThanExpected()
    {
        DeniedCheck check = new() { Minimum = 2 };

        var actual = await check.RunAsync(ContextOf(toolCalls: calls), Token);

        actual.Should().Be(new CheckOutcome("denied call", false, "The permissions denied 1 tool call(s), and the check expects at least 2."));
    }

    [Fact]
    public void Problem_Should_BeReported_WhenNoDeniedCallIsExpected()
    {
        new DeniedCheck { Minimum = 0 }.Problem(Scenario).Should().Be("expects fewer than one denied call.");
        new DeniedCheck().Problem(Scenario).Should().BeNull();
    }
}
