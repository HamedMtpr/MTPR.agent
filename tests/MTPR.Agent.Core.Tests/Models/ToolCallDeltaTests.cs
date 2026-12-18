using MTPR.Agent.Core.Models;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Models;

public sealed class ToolCallDeltaTests : UnitTest
{
    [Fact]
    public void Assemble_Should_PutThePartsOfEveryCallTogether_InTheOrderOfTheirPositions()
    {
        ToolCallDelta[] deltas =
        [
            new(1, "call_b", "list_directory", string.Empty),
            new(0, "call_a", "read_file", "{\"path\":") { Signature = "sig" },
            new(0, null, null, "\"a.md\"}"),
            new(1, "ignored", "ignored", string.Empty) { Signature = "later" },
            new(2, null, null, string.Empty),
        ];

        var actual = ToolCallDelta.Assemble(deltas);

        // The first identifier, name and signature of a call count; a call whose arguments never came has none to read.
        actual.Should().Equal(
            new NativeToolCall("call_a", "read_file", """{"path":"a.md"}""") { Signature = "sig" },
            new NativeToolCall("call_b", "list_directory", "{}") { Signature = "later" },
            new NativeToolCall(string.Empty, string.Empty, "{}"));
    }

    [Fact]
    public void Assemble_Should_ReturnNoCall_ForAStreamWithoutCalls()
    {
        ToolCallDelta.Assemble([]).Should().BeEmpty();
    }

    [Fact]
    public void Assemble_Should_Throw_When_ThePartsAreMissing()
    {
        var act = () => ToolCallDelta.Assemble(null!);

        act.Should().Throw<ArgumentNullException>();
    }
}
