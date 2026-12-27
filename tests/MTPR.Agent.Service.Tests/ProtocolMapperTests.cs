using System.Text.Json;
using MTPR.Agent.Client;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Models.Repositories;
using MTPR.Agent.Hosting;
using MTPR.Agent.Service.Protocol;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Service.Tests;

public sealed class ProtocolMapperTests : UnitTest
{
    private static readonly DateTimeOffset time = new(2026, 12, 25, 9, 30, 0, TimeSpan.Zero);

    [Fact]
    public void Event_Should_CarryWhatCameOfACall_AndReadTheSameAfterItWasSent()
    {
        ToolCallReport call = new("call-3-1.2", "run_tests", JsonElement.Parse("""{"project":"tests"}"""))
        {
            ParentId = "call-3-1",
            Status = ToolStatus.Failed,
            Result = "One test failed.",
            Changes =
            [
                new("src/B.cs", FileChangeType.Renamed, 0, 0, string.Empty) { OldPath = "src/A.cs" },
                new("logo.png", FileChangeType.Added, 0, 0, null),
            ],
            FurtherChanges = 4,
            Diagnostics = [new("src/B.cs", 3, 7, "warning", "CS0168", "The variable is not used.")],
            Tests = new(12, 1, 2, [new("Shop.ParserTests.Parse", "Expected 1, but found 2.")]),
        };

        var actual = sent(new AgentProgressEvent(5, time, "run-1", new(AgentEventKind.ToolCompleted, 3, "run_tests (call-3-1.2): Failed") { Call = call }));

        actual.Should().BeEquivalentTo(new { Sequence = 5L, Type = ServiceEventTypes.Agent, Time = time, Run = "run-1", Kind = "toolCompleted", Iteration = 3 });
        actual.Call!.Arguments.GetRawText().Should().Be("""{"project":"tests"}""");
        actual.Call.Should().BeEquivalentTo(
            new ToolCallInfo("call-3-1.2", "run_tests", default)
            {
                Parent = "call-3-1",
                Status = "failed",
                Result = "One test failed.",
                Changes = [new("src/B.cs", "renamed", 0, 0, "") { OldPath = "src/A.cs" }, new("logo.png", "added", 0, 0, null)],
                FurtherChanges = 4,
                Diagnostics = [new("src/B.cs", 3, 7, "warning", "CS0168", "The variable is not used.")],
                Tests = new(12, 1, 2, [new("Shop.ParserTests.Parse", "Expected 1, but found 2.")]),
            },
            options => options.Excluding(info => info.Arguments));
    }

    [Fact]
    public void Event_Should_LeaveOutWhatDoesNotBelongToIt()
    {
        ToolCallReport call = new("call-1-1", "read_file", JsonElement.Parse("""{"path":"README.md"}"""));

        jsonOf(new AgentProgressEvent(1, time, "run-1", new(AgentEventKind.ToolStarted, 1, "read_file (call-1-1)") { Call = call })).Should().Be(oneLine(
            """
            {"sequence":1,"type":"agent","time":"2026-12-25T09:30:00+00:00","run":"run-1","kind":"toolStarted","iteration":1,"message":"read_file (call-1-1)",
            "call":{"id":"call-1-1","tool":"read_file","arguments":{"path":"README.md"},"changes":[],"furtherChanges":0,"diagnostics":[]}}
            """));
        jsonOf(new RunStartedEvent(2, time, "run-1", SessionTask.Coding("Greet Ada."), "tests")).Should().Be(oneLine(
            """
            {"sequence":2,"type":"run.started","time":"2026-12-25T09:30:00+00:00","run":"run-1",
            "task":{"kind":"coding","text":"Greet Ada.","engineeringKind":"general","target":"","identifier":""},"client":"tests"}
            """));
        jsonOf(new RunEndedEvent(3, time, "run-1", new(AgentStatus.Failed, "Nothing was done."))).Should().Be(
            """{"sequence":3,"type":"run.ended","time":"2026-12-25T09:30:00+00:00","run":"run-1","result":{"status":"failed","summary":"Nothing was done.","iterations":0,"usage":null}}""");
    }

    [Fact]
    public void Client_Should_ReadTheMessagesOfAServiceThatDoesNotKnowTheNewFields()
    {
        var approval = JsonSerializer.Deserialize<ApprovalInfo>(
            """{"id":"run-1-approval-1","run":"run-1","action":"write_file","details":"Write.","requestedAt":"2026-12-25T09:30:00+00:00","expiresAt":null}""",
            ServiceProtocol.Json)!;
        var call = JsonSerializer.Deserialize<ToolCallInfo>("""{"id":"call-1-1","tool":"read_file","arguments":{}}""", ServiceProtocol.Json)!;

        approval.Changes.Should().BeEmpty();
        call.Changes.Should().BeEmpty();
        call.Diagnostics.Should().BeEmpty();
    }

    [Fact]
    public void Message_Should_SayInItsJsonThatItStartsANewConversation_OnlyWhenItDoes()
    {
        JsonSerializer.Serialize(TaskRequest.Message("Hello?", newConversation: true), ServiceProtocol.Json).Should().Contain("\"newConversation\":true");
        JsonSerializer.Serialize(TaskRequest.Message("Hello?"), ServiceProtocol.Json).Should().NotContain("newConversation");
    }

    [Fact]
    public void Request_Should_SayInItsJsonThatItJoinsASession_OnlyWhenItDoes()
    {
        OpenSessionRequest request = new("/work/sample");

        JsonSerializer.Serialize(request with { Join = true }, ServiceProtocol.Json).Should().Contain("\"join\":true");
        JsonSerializer.Serialize(request, ServiceProtocol.Json).Should().NotContain("join");
    }

    private static string oneLine(string json) => json.ReplaceLineEndings(string.Empty);

    private static string jsonOf(SessionEvent happened) => JsonSerializer.Serialize(ProtocolMapper.EventOf(happened), ServiceProtocol.Json);

    private static ServiceEvent sent(SessionEvent happened) => JsonSerializer.Deserialize<ServiceEvent>(jsonOf(happened), ServiceProtocol.Json)!;
}
