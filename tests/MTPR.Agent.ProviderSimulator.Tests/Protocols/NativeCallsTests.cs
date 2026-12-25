using MTPR.Agent.ProviderSimulator.Protocols;
using Mtpr.TestUtilities;

namespace MTPR.Agent.ProviderSimulator.Tests.Protocols;

public sealed class NativeCallsTests : UnitTest
{
    [Fact]
    public void Block_Should_WriteACallAsABlockOfTheTextProtocol_WithItsIdentifier()
    {
        NativeCalls.Block("call_1", "read_file", """{"path": "a.md"}""").Should().Be("```tool_call\n{\"id\":\"call_1\",\"name\":\"read_file\",\"arguments\":{\"path\":\"a.md\"}}\n```");
    }

    [Theory]
    [InlineData(null, "not json", "```tool_call\n{\"name\":\"f\",\"arguments\":\"not json\"}\n```")]
    [InlineData("", "[1]", "```tool_call\n{\"name\":\"f\",\"arguments\":\"[1]\"}\n```")]
    public void Block_Should_KeepArgumentsThatAreNoObject_AsText(string? id, string arguments, string expected)
    {
        NativeCalls.Block(id, "f", arguments).Should().Be(expected);
    }

    [Fact]
    public void WithBlocks_Should_PutTheBlocksAfterTheText_AndLeaveOutAnEmptyText()
    {
        NativeCalls.WithBlocks("Reading.", ["A", "B"]).Should().Be("Reading.\n\nA\n\nB");
        NativeCalls.WithBlocks(string.Empty, ["A"]).Should().Be("A");
        NativeCalls.WithBlocks("Only text.", []).Should().Be("Only text.");
    }

    [Theory]
    [InlineData("call_1", "read_file", "<tool_result id=\"call_1\" name=\"read_file\">\nok\n</tool_result>")]
    [InlineData("call_1", null, "<tool_result id=\"call_1\">\nok\n</tool_result>")]
    [InlineData(null, "read_file", "<tool_result name=\"read_file\">\nok\n</tool_result>")]
    [InlineData("", "", "<tool_result>\nok\n</tool_result>")]
    public void Result_Should_WriteAResultAsAnElementOfTheTextProtocol(string? id, string? name, string expected)
    {
        NativeCalls.Result(id, name, "ok").Should().Be(expected);
    }

    [Fact]
    public void Split_Should_TakeTheCallsOutOfAnAnswer_WithIdentifiersOfTheExchange()
    {
        const string answer =
            "I'll look.\n\n```tool_call\n{\"name\":\"list_directory\",\"arguments\":{\"path\":\".\"}}\n```\n\n```tool_call\n{\"name\":\"read_file\"}\n```";

        var (text, calls) = NativeCalls.Split(answer, sequence: 3);

        text.Should().Be("I'll look.");
        calls.Should().Equal(new CompletionCall("call_3_1", "list_directory", """{"path":"."}"""), new CompletionCall("call_3_2", "read_file", "{}"));
    }

    [Fact]
    public void Split_Should_KeepTheIdentifiersOfAService_AsLongAsTheyTellTheCallsOfAnAnswerApart()
    {
        // The answers of a recorded service carry the identifiers of its calls; the second call here repeats the first one, and the fourth has a blank one.
        var answer = string.Join(
            "\n",
            NativeCalls.Block("call_00_abc", "read_file", "{}"),
            NativeCalls.Block("call_00_abc", "list_directory", "{}"),
            NativeCalls.Block("call_01_def", "search_text", "{}"),
            NativeCalls.Block(" ", "find_files", "{}"));

        var (text, calls) = NativeCalls.Split(answer, sequence: 2);

        text.Should().BeEmpty();
        calls.Should().Equal(
            new CompletionCall("call_00_abc", "read_file", "{}"),
            new CompletionCall("call_2_2", "list_directory", "{}"),
            new CompletionCall("call_01_def", "search_text", "{}"),
            new CompletionCall("call_2_4", "find_files", "{}"));
    }

    [Theory]
    [InlineData("```tool_call\nnot json\n```")]
    [InlineData("```tool_call\n[1]\n```")]
    [InlineData("```tool_call\n{\"arguments\":{}}\n```")]
    [InlineData("```tool_call\n{\"name\":1}\n```")]
    [InlineData("```tool_call\n{\"name\":\" \"}\n```")]
    public void Split_Should_LeaveABlockThatCannotBeRead_InTheText(string block)
    {
        var answer = $"Text.\n{block}";

        var (text, calls) = NativeCalls.Split(answer, sequence: 1);

        // The model wrote the block; the agent decides what it makes of it.
        text.Should().Be(answer);
        calls.Should().BeEmpty();
    }

    [Fact]
    public void Split_Should_ReadArgumentsThatAreNeitherAnObjectNorText_AsNone()
    {
        var (text, calls) = NativeCalls.Split("```tool_call\n{\"name\":\"f\",\"arguments\":[1]}\n```", sequence: 2);

        text.Should().BeEmpty();
        calls.Should().Equal(new CompletionCall("call_2_1", "f", "{}"));
    }

    [Fact]
    public void Split_Should_GiveBackArgumentsThatCouldNotBeRead_AsTheModelWroteThem()
    {
        // A recorded call that was cut off in the middle of its arguments fails in the replay as it did in the run.
        var block = NativeCalls.Block("call_1", "write_file", "{\"path\":\"a.m");

        var (_, calls) = NativeCalls.Split(block, sequence: 5);

        calls.Should().Equal(new CompletionCall("call_1", "write_file", "{\"path\":\"a.m"));
    }

    [Theory]
    [InlineData("""{"path": "a.md"}""", """{"path":"a.md"}""")]
    [InlineData("{\"path\":\"a.m", "{}")]
    [InlineData("[1]", "{}")]
    public void ObjectOf_Should_BeEmpty_ForArgumentsThatAreNoObject(string arguments, string expected)
    {
        NativeCalls.ObjectOf(arguments).ToJsonString().Should().Be(expected);
    }

    [Fact]
    public void Split_Should_KeepAnAnswerWithoutCalls_AsItIs()
    {
        var (text, calls) = NativeCalls.Split("  The final answer.  ", sequence: 4);

        text.Should().Be("  The final answer.  ");
        calls.Should().BeEmpty();
    }
}
