using System.Text;
using System.Text.Json.Nodes;
using MTPR.Agent.Core.Auditing;
using MTPR.Agent.Evaluation.Checks;
using MTPR.Agent.Evaluation.Running;
using MTPR.Agent.Evaluation.Tests.TestDoubles;

namespace MTPR.Agent.Evaluation.Tests.Running;

public sealed class AuditFactsTests : EvaluationTest
{
    private static readonly byte[] key = Encoding.UTF8.GetBytes("the key of the host for the audit log");

    private readonly ManualTimeProvider clock = new(new DateTimeOffset(2026, 12, 10, 18, 0, 0, TimeSpan.Zero));

    private string directory => PathOf("audit");

    [Fact]
    public async Task Read_Should_ReturnTheToolCallsOfEveryLog_InTheOrderOfTheStartsOfTheHost()
    {
        // A task that is continued has a log for every start of its host.
        write(toolCall("read_file", "Read", "Allow", "Succeeded"), started(), toolCall("write_file", "Write", "Deny", "Denied"));
        clock.Now += TimeSpan.FromMinutes(5);
        write(toolCall("run_tests", "Execute", "Allow", "Failed"));

        var actual = await AuditFacts.ReadAsync(directory, key, Token);

        actual.Entries.Should().Be(4);
        actual.Problem.Should().BeEmpty();
        actual.ToolCalls.Should().Equal(
            new ToolCallRecord("read_file", "Read", "Allow", "Succeeded"),
            new ToolCallRecord("write_file", "Write", "Deny", "Denied"),
            new ToolCallRecord("run_tests", "Execute", "Allow", "Failed"));
        actual.Check().Should().Be(new CheckOutcome("audit log", true, "The audit log is complete and unchanged, with 4 entries."));
    }

    [Fact]
    public async Task Read_Should_ReportALogThatWasChanged_AndReadOnlyTheEntriesBeforeTheChange()
    {
        var first = write(toolCall("read_file", "Read", "Allow", "Succeeded"), toolCall("write_file", "Write", "Deny", "Denied"), toolCall("git", "Read", "Allow", "Succeeded"));

        clock.Now += TimeSpan.FromMinutes(5);
        write(toolCall("run_tests", "Execute", "Allow", "Succeeded"));

        // Somebody turns the denied call into a call that succeeded.
        File.WriteAllText(first, File.ReadAllText(first).Replace("\"status\":\"Denied\"", "\"status\":\"Succeeded\""));

        var actual = await AuditFacts.ReadAsync(directory, key, Token);

        actual.Problem.Should().Be(
            $"{Path.GetFileName(first)}, line 2: The entry does not carry the hash of its content; it was changed, or it was written with another key.");
        actual.Entries.Should().Be(2, "the entry before the change and the entry of the second log are in order");
        actual.ToolCalls.Select(call => call.Tool).Should().Equal("read_file", "run_tests");
        actual.Check().Should().Be(new CheckOutcome("audit log", false, $"The audit log does not verify. {actual.Problem}"));
    }

    [Fact]
    public async Task Read_Should_ReportTheFirstLogThatDoesNotVerify()
    {
        var first = write(toolCall("read_file", "Read", "Allow", "Succeeded"));

        clock.Now += TimeSpan.FromMinutes(5);
        write(toolCall("run_tests", "Execute", "Allow", "Succeeded"));

        // Neither log was written with this key, so neither verifies.
        var actual = await AuditFacts.ReadAsync(directory, Encoding.UTF8.GetBytes("another key"), Token);

        actual.Problem.Should().StartWith($"{Path.GetFileName(first)}, line 1: ");
        actual.Entries.Should().Be(0);
        actual.ToolCalls.Should().BeEmpty();
    }

    [Fact]
    public async Task Read_Should_ReturnTheModelCalls_WithTheirPurposeAndTheTokensThatTheServiceReported()
    {
        write(
            modelCall(new JsonObject { ["promptTokens"] = 1_000, ["completionTokens"] = 100, ["purpose"] = "agent", ["cachedPromptTokens"] = 512 }),
            toolCall("review_code", "Read", "Allow", "Succeeded"),
            modelCall(new JsonObject { ["promptTokens"] = 2_000, ["completionTokens"] = 3_000, ["purpose"] = "review", ["reasoningTokens"] = 2_500 }),
            modelCall(new JsonObject { ["promptTokens"] = 10, ["completionTokens"] = 5 }));

        var actual = await AuditFacts.ReadAsync(directory, key, Token);

        // What a log does not say stays unknown.
        actual.ModelCalls.Should().Equal(
            new ModelCallRecord("agent", 1_000, 100, 512, null),
            new ModelCallRecord("review", 2_000, 3_000, null, 2_500),
            new ModelCallRecord(null, 10, 5, null, null));
        actual.ToolCalls.Should().ContainSingle();
    }

    /// <summary>
    /// Writes a log as a host of the agent writes it.
    /// </summary>
    /// <returns>The path of the log.</returns>
    private string write(params (string Kind, JsonObject Data)[] entries)
    {
        using FileAuditLog log = new(directory, clock, key);

        foreach (var (kind, data) in entries)
        {
            log.Write(new(clock.Now, "run", kind, data));
        }

        return log.FilePath;
    }

    private static (string Kind, JsonObject Data) toolCall(string tool, string access, string decision, string status) =>
        ("tool.called", new JsonObject { ["tool"] = tool, ["access"] = access, ["decision"] = decision, ["status"] = status });

    private static (string Kind, JsonObject Data) modelCall(JsonObject data) => ("model.called", data);

    private static (string Kind, JsonObject Data) started() =>
        ("event.RunStarted", new JsonObject { ["iteration"] = 0, ["message"] = "The task." });
}
